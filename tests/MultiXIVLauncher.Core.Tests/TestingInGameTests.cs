using System.Text.Json.Nodes;
using MultiXIVLauncher.Core.Dalamud;
using MultiXIVLauncher.Core.Overrides;
using MultiXIVLauncher.Core.Plugins;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>The testing choices of the Plugins page, written where Dalamud looks when it updates plugins in game.</summary>
public sealed class TestingInGameTests : IDisposable
{
    private const string ListType = "System.Collections.Generic.List`1[[Dalamud.Configuration.Internal.PluginTestingOptIn, Dalamud]], System.Private.CoreLib";
    private const string EntryType = "Dalamud.Configuration.Internal.PluginTestingOptIn, Dalamud";
    private const string Id = "11111111-1111-1111-1111-111111111111";
    private const string DalamudConfig = @"Characters\1\AppData\Roaming\XIVLauncher\dalamudConfig.json";

    private static readonly InstalledPlugin A = new("A", "Plugin A", "1.0", Guid.Parse(Id), null);
    private static readonly Dictionary<string, bool> Yes = new() { ["A"] = true };
    private static readonly Dictionary<string, bool> No = new() { ["A"] = false };

    private readonly TempRoot _root = new();
    private readonly string _config;

    public TestingInGameTests() => _config = _root.At("dalamudConfig.json");

    public void Dispose() => _root.Dispose();

    private JsonObject Config => JsonNode.Parse(File.ReadAllText(_config))!.AsObject();

    private static string Entry(string name) => $$"""{ "$type": "{{EntryType}}", "InternalName": "{{name}}", "Branch": "testing-live" }""";

    private static string Wrapped(string entries) => $$"""{ "$type": "{{ListType}}", "$values": [ {{entries}} ] }""";

    /// <summary>A config where the plugin itself is already in order, so that only the testing choices can change.</summary>
    private void WriteConfig(string? optIns, bool enabled)
    {
        string list = optIns is null ? "" : $$""" "PluginTestingOptIns": {{optIns}}, """;
        string test = enabled ? "true" : "false";
        File.WriteAllText(_config, $$"""
            { {{list}} "DoPluginTest": {{test}},
              "DefaultProfile": { "Plugins": { "$type": "T", "$values": [ { "InternalName": "A", "WorkingPluginId": "{{Id}}", "IsEnabled": true } ] } } }
            """);
    }

    private bool Sync(IReadOnlyDictionary<string, bool>? testing) => DalamudConfigEditor.SyncPlugins(_config, [A], null, testing);

    private static void AssertSame(string expected, JsonNode? actual) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), actual), actual?.ToJsonString());

    [Fact]
    public void A_chosen_plugin_is_added_as_Dalamud_does()
    {
        WriteConfig(Wrapped(""), enabled: false);

        Assert.True(Sync(Yes));

        AssertSame(Wrapped(Entry("A")), Config["PluginTestingOptIns"]);
        Assert.True((bool)Config["DoPluginTest"]!);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_plugin_given_up_is_removed_and_the_others_stay(bool enabled)
    {
        WriteConfig(Wrapped(Entry("A") + "," + Entry("B")), enabled);

        Assert.True(Sync(No));

        AssertSame(Wrapped(Entry("B")), Config["PluginTestingOptIns"]);
        Assert.Equal(enabled, (bool)Config["DoPluginTest"]!);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Choices_made_in_game_are_left_alone(bool noList)
    {
        WriteConfig(Wrapped(Entry("A") + "," + Entry("B")), enabled: true);
        string before = File.ReadAllText(_config);

        Assert.False(Sync(noList ? null : new Dictionary<string, bool>()));

        Assert.Equal(before, File.ReadAllText(_config));
    }

    [Fact]
    public void Nothing_is_written_when_the_choice_is_already_there()
    {
        WriteConfig(Wrapped(Entry("A")), enabled: true);
        string before = File.ReadAllText(_config);

        Assert.False(Sync(Yes));

        Assert.Equal(before, File.ReadAllText(_config));
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("null", "")]
    [InlineData("""[ { "InternalName": "B" } ]""", """{ "InternalName": "B" }, """)]
    public void An_unusual_list_is_put_in_order(string? optIns, string kept)
    {
        WriteConfig(optIns, enabled: false);

        Assert.True(Sync(Yes));

        AssertSame(Wrapped(kept + Entry("A")), Config["PluginTestingOptIns"]);
    }

    [Fact]
    public void Giving_up_a_plugin_creates_no_list()
    {
        WriteConfig(null, enabled: false);

        Assert.False(Sync(No));
        Assert.False(Config.ContainsKey("PluginTestingOptIns"));
    }

    [Fact]
    public void A_new_character_gets_the_plugin_and_the_choice()
    {
        Assert.True(Sync(Yes));

        AssertSame(Wrapped(Entry("A")), Config["PluginTestingOptIns"]);
        Assert.Equal("A", (string)Config["DefaultProfile"]!["Plugins"]!["$values"]![0]!["InternalName"]!);
    }

    [Fact]
    public void The_backup_is_the_file_from_before_every_change()
    {
        File.WriteAllText(_config, """{ "Mine": 1 }""");

        Assert.True(Sync(Yes));

        Assert.Equal("""{ "Mine": 1 }""", File.ReadAllText(_config + ".mxl.bak"));
    }

    [Fact]
    public void A_choice_is_written_even_before_any_plugin_is_installed()
    {
        File.WriteAllText(_config, """{ "Mine": 1 }""");

        Assert.True(DalamudConfigEditor.SyncPlugins(_config, [], null, Yes));

        AssertSame(Wrapped(Entry("A")), Config["PluginTestingOptIns"]);
    }

    [Fact]
    public void The_settings_of_a_group_do_not_erase_the_choice()
    {
        _root.Write(@"Groups\2\dalamudConfig.json", $$"""{ "DoPluginTest": false, "PluginTestingOptIns": {{Wrapped("")}} }""");
        _root.Write(@"Shared\XIVLauncher\installedPlugins\A\1.0.0.0\A.json", $$"""{ "InternalName": "A", "WorkingPluginId": "{{Id}}" }""");

        LaunchPreparer.Prepare(_root.Layout, new PluginStore(_root.Layout), new(1, null, false, false, [new(2, null, false, true)]), Yes);

        JsonNode config = JsonNode.Parse(_root.Read(DalamudConfig))!;
        AssertSame(Wrapped(Entry("A")), config["PluginTestingOptIns"]);
        Assert.True((bool)config["DoPluginTest"]!);
    }
}
