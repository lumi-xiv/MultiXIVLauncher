using System.Text.Json.Nodes;
using MultiXIVLauncher.Core.Dalamud;
using MultiXIVLauncher.Core.Overrides;
using MultiXIVLauncher.Core.Plugins;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>Dalamud only tells about updates, since the launcher installs them. Added after 4.0.0.</summary>
public sealed class NotifyOnlyTests : IDisposable
{
    private const string Config = @"Characters\1\AppData\Roaming\XIVLauncher\dalamudConfig.json";
    private const string Id = "11111111-1111-1111-1111-111111111111";

    private readonly TempRoot _root = new();

    public void Dispose() => _root.Dispose();

    private bool NotifyOnly() => DalamudConfigEditor.NotifyOnly(_root.At(Config));

    private static string Preference(string kind) =>
        $$"""{ "AutoUpdateBehavior": 0, "PluginAutoUpdatePreferences": { "$type": "x", "$values": [ { "WorkingPluginId": "{{Id}}"{{kind}} } ] } }""";

    public static TheoryData<string> WouldInstall =>
    [
        """{ "AutoUpdateBehavior": 2 }""",
        """{ "AutoUpdateBehavior": 3, "Other": [1, "é"] }""",
        """{ "AutoUpdatePlugins": true }""",
        """{ "AutoUpdateBehavior": null, "AutoUpdatePlugins": true }""",
        Preference(", \"Kind\": 1"),
        Preference(""),
    ];

    [Theory]
    [MemberData(nameof(WouldInstall))]
    public void Updates_are_only_told(string before)
    {
        _root.Write(Config, before);

        Assert.True(NotifyOnly());

        JsonNode expected = JsonNode.Parse(before)!;
        expected["AutoUpdateBehavior"] = 1;
        Assert.True(JsonNode.DeepEquals(expected, JsonNode.Parse(_root.Read(Config))), _root.Read(Config));
        Assert.Equal(before, _root.Read(Config + ".mxl.bak"));
        Assert.False(NotifyOnly());
    }

    public static TheoryData<string> WouldNot =>
    [
        """{ "AutoUpdateBehavior": 0 }""",
        """{ "AutoUpdateBehavior": 1, "AutoUpdatePlugins": true }""",
        """{ "AutoUpdateBehavior": "x" }""",
        """{ "AutoUpdatePlugins": false }""",
        "{}",
        Preference(", \"Kind\": 0"),
    ];

    [Theory]
    [MemberData(nameof(WouldNot))]
    public void What_already_installs_nothing_stays(string before)
    {
        _root.Write(Config, before);

        Assert.False(NotifyOnly());

        Assert.Equal(before, _root.Read(Config));
        Assert.False(File.Exists(_root.At(Config + ".mxl.bak")));
    }

    [Fact]
    public void A_character_never_started_gets_no_file()
    {
        Assert.False(NotifyOnly());
        Assert.False(File.Exists(_root.At(Config)));
    }

    private IReadOnlyList<string> Prepare(bool notifyOnly, bool ofGroup, List<string>? errors = null) =>
        LaunchPreparer.Prepare(_root.Layout, new PluginStore(_root.Layout), new(1, null, false, false, [new(2, null, false, ofGroup)]), onError: e => errors?.Add(e), notifyOnly: notifyOnly);

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 3)]
    public void The_settings_of_a_group_do_not_bring_updates_back(bool notifyOnly, int expected)
    {
        const string before = """{ "AutoUpdateBehavior": 1, "Mine": true }""";
        _root.Write(Config, before);
        _root.Write(@"Groups\2\dalamudConfig.json", """{ "AutoUpdateBehavior": 3 }""");

        Prepare(notifyOnly, ofGroup: true);

        Assert.Equal(expected, (int)JsonNode.Parse(_root.Read(Config))!["AutoUpdateBehavior"]!);
        Assert.Equal(before, _root.Read(Config + ".mxl.bak"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_backup_is_the_file_from_before_every_change(bool newPlugin)
    {
        const string before = """{ "AutoUpdateBehavior": 3 }""";
        _root.Write(Config, before);
        if (newPlugin)
            _root.Write(@"Shared\XIVLauncher\installedPlugins\A\1.0\A.json", $$"""{ "InternalName": "A", "WorkingPluginId": "{{Id}}" }""");

        IReadOnlyList<string> done = Prepare(notifyOnly: true, ofGroup: false);

        Assert.Equal(before, _root.Read(Config + ".mxl.bak"));
        Assert.Equal(newPlugin ? 2 : 1, done.Count);
        Assert.Equal(1, (int)JsonNode.Parse(_root.Read(Config))!["AutoUpdateBehavior"]!);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("[]")]
    public void A_damaged_file_is_told_and_left_alone(string damaged)
    {
        List<string> errors = [];
        _root.Write(Config, damaged);

        Assert.Empty(Prepare(notifyOnly: true, ofGroup: false, errors));

        Assert.Single(errors);
        Assert.Equal(damaged, _root.Read(Config));
    }
}
