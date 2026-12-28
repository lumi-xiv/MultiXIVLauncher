using System.Text.Json.Nodes;
using MultiXIVLauncher.Core.Dalamud;
using MultiXIVLauncher.Core.Plugins;

namespace MultiXIVLauncher.Core.Tests;

public sealed class DalamudConfigEditorTests : IDisposable
{
    private const string OldId = "00000000-0000-0000-0000-0000000000aa";
    private const string NewId = "11111111-1111-1111-1111-111111111111";
    private static readonly InstalledPlugin A = new("A", "Plugin A", "1.0", Guid.Parse(NewId), null);

    private readonly TempRoot _root = new();
    private readonly string _config;

    public DalamudConfigEditorTests() => _config = _root.At("dalamudConfig.json");

    public void Dispose() => _root.Dispose();

    private JsonNode Config => JsonNode.Parse(File.ReadAllText(_config))!;

    private JsonArray Entries => Config["DefaultProfile"]!["Plugins"]!["$values"]!.AsArray();

    private static string Entry(string name, bool enabled) =>
        $$"""{ "InternalName": "{{name}}", "WorkingPluginId": "{{OldId}}", "IsEnabled": {{(enabled ? "true" : "false")}} }""";

    private void WriteConfig(string entries) =>
        File.WriteAllText(_config, $$"""{ "Other": 1, "DefaultProfile": { "Name": "P", "Plugins": { "$type": "T", "$values": [ {{entries}} ] } } }""");

    private static (string, string, bool) Read(JsonNode? entry) =>
        ((string)entry!["InternalName"]!, (string)entry["WorkingPluginId"]!, (bool)entry["IsEnabled"]!);

    [Fact]
    public void A_template_changes_the_settings_but_never_the_plugin_profiles()
    {
        string template = _root.Write("template.json",
            """{ "Scale": 2, "Nothing": null, "DefaultProfile": "t", "SavedProfiles": "t", "ProfilesEnabled": "t", "ProfilesHasSeenTutorial": "t" }""");
        File.WriteAllText(_config, """{ "Scale": 1, "Mine": "kept", "DefaultProfile": "c", "SavedProfiles": "c" }""");

        Assert.True(DalamudConfigEditor.ApplyTemplate(template, _config));

        JsonNode expected = JsonNode.Parse("""{ "Scale": 2, "Mine": "kept", "DefaultProfile": "c", "SavedProfiles": "c", "Nothing": null }""")!;
        Assert.True(JsonNode.DeepEquals(expected, Config), Config.ToJsonString());
    }

    [Fact]
    public void A_template_creates_a_missing_config()
    {
        string template = _root.Write("template.json", """{ "Scale": 2 }""");
        string config = _root.At(@"new\dalamudConfig.json");

        Assert.True(DalamudConfigEditor.ApplyTemplate(template, config));
        Assert.Equal(2, (int)JsonNode.Parse(File.ReadAllText(config))!["Scale"]!);
    }

    [Fact]
    public void A_missing_template_changes_nothing()
    {
        Assert.False(DalamudConfigEditor.ApplyTemplate(_root.At("missing.json"), _config));
        Assert.False(File.Exists(_config));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("A", true)]
    [InlineData("B", false)]
    public void A_new_plugin_is_enabled_only_if_it_is_wanted(string? wanted, bool enabled)
    {
        Assert.True(DalamudConfigEditor.SyncPlugins(_config, [A], wanted is null ? null : new HashSet<string> { wanted }));

        Assert.Equal(("A", NewId, enabled), Read(Assert.Single(Entries)));
    }

    [Theory]
    [InlineData(null, true, true)]
    [InlineData(null, false, false)]
    [InlineData("A", false, true)]
    [InlineData("B", true, false)]
    public void A_known_plugin_follows_the_list_or_keeps_its_state(string? wanted, bool before, bool after)
    {
        WriteConfig(Entry("A", before));

        DalamudConfigEditor.SyncPlugins(_config, [A], wanted is null ? null : new HashSet<string> { wanted });

        Assert.Equal(("A", NewId, after), Read(Assert.Single(Entries)));
        Assert.Equal(1, (int)Config["Other"]!);
        Assert.Equal("P", (string)Config["DefaultProfile"]!["Name"]!);
    }

    [Fact]
    public void An_entry_without_its_plugin_is_left_as_it_is()
    {
        WriteConfig(Entry("Gone", true));

        DalamudConfigEditor.SyncPlugins(_config, [A], new HashSet<string> { "A" });

        Assert.Equal([("Gone", OldId, true), ("A", NewId, true)], Entries.Select(Read));
    }

    [Fact]
    public void A_plain_plugin_array_is_rewritten_in_the_format_of_Dalamud()
    {
        File.WriteAllText(_config, $$"""{ "DefaultProfile": { "Plugins": [ {{Entry("A", true)}} ] } }""");

        DalamudConfigEditor.SyncPlugins(_config, [A], null);

        Assert.Equal(("A", NewId, true), Read(Assert.Single(Entries)));
        Assert.StartsWith("System.Collections.Generic.List`1[[", (string)Config["DefaultProfile"]!["Plugins"]!["$type"]!);
    }

    [Theory]
    [InlineData("[ {0} ]", "[ {0} ]")]
    [InlineData("{{ \"$values\": [ {0} ] }}", "{{ \"$values\": [ {0} ] }}")]
    public void Saved_profiles_get_the_new_plugin_ids_and_keep_their_state(string profiles, string plugins)
    {
        string profile = $$"""{ "Plugins": {{string.Format(plugins, Entry("A", false))}} }""";
        File.WriteAllText(_config, $$"""{ "SavedProfiles": {{string.Format(profiles, profile)}} }""");

        DalamudConfigEditor.SyncPlugins(_config, [A], new HashSet<string> { "A" });

        JsonNode saved = Config["SavedProfiles"]!;
        JsonNode list = (saved is JsonObject ? saved["$values"]! : saved)[0]!["Plugins"]!;
        Assert.Equal(("A", NewId, false), Read((list is JsonObject ? list["$values"]! : list)[0]));
    }

    [Fact]
    public void A_change_keeps_a_copy_of_the_previous_config()
    {
        WriteConfig(Entry("A", false));
        string before = File.ReadAllText(_config);

        DalamudConfigEditor.SyncPlugins(_config, [A], new HashSet<string> { "A" });

        Assert.Equal(before, File.ReadAllText(_config + ".mxl.bak"));
        Assert.False(File.Exists(_config + ".mxl.tmp"));
    }

    [Fact]
    public void An_up_to_date_config_is_not_written_again()
    {
        DalamudConfigEditor.SyncPlugins(_config, [A], null);
        DateTime date = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(_config, date);

        Assert.False(DalamudConfigEditor.SyncPlugins(_config, [A], null));
        Assert.Equal(date, File.GetLastWriteTimeUtc(_config));
        Assert.False(File.Exists(_config + ".mxl.bak"));
    }

    [Fact]
    public void No_config_is_created_when_no_plugin_is_installed()
    {
        Assert.False(DalamudConfigEditor.SyncPlugins(_config, [], null));
        Assert.False(DalamudConfigEditor.SyncPlugins(_config, [], new HashSet<string> { "A" }));
        Assert.False(File.Exists(_config));
    }
}
