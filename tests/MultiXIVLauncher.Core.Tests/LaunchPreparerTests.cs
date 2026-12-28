using System.Text.Json.Nodes;
using MultiXIVLauncher.Core.Overrides;
using MultiXIVLauncher.Core.Plugins;

namespace MultiXIVLauncher.Core.Tests;

public sealed class LaunchPreparerTests : IDisposable
{
    private const string GameDir = @"Characters\1\Documents\My Games\FINAL FANTASY XIV - A Realm Reborn\";
    private const string DalamudConfig = @"Characters\1\AppData\Roaming\XIVLauncher\dalamudConfig.json";
    private const string Id = "11111111-1111-1111-1111-111111111111";

    private readonly TempRoot _root = new();

    public void Dispose() => _root.Dispose();

    private IReadOnlyList<string> Prepare(CharacterSettings character) =>
        LaunchPreparer.Prepare(_root.Layout, new PluginStore(_root.Layout), character);

    [Fact]
    public void Applies_the_settings_of_the_group_before_a_launch()
    {
        _root.Write(@"Groups\2\GameConfig\FFXIV.cfg", "group");
        _root.Write(GameDir + "FFXIV.cfg", "character");
        _root.Write(GameDir + @"FFXIV_CHR1\HOTBAR.DAT", "hotbar");
        _root.Write(@"Groups\2\dalamudConfig.json", """{ "GlobalUiScale": 1.5 }""");
        _root.Write(@"Shared\XIVLauncher\installedPlugins\A\1.0.0.0\A.json", $$"""{ "InternalName": "A", "WorkingPluginId": "{{Id}}" }""");

        IReadOnlyList<string> done = Prepare(new(1, null, false, false, [new(2, ["A"], true, true)]));

        Assert.Equal(3, done.Count);
        Assert.Equal("group", _root.Read(GameDir + "FFXIV.cfg"));
        Assert.Equal("hotbar", _root.Read(GameDir + @"FFXIV_CHR1\HOTBAR.DAT"));
        JsonNode config = JsonNode.Parse(_root.Read(DalamudConfig))!;
        Assert.Equal(1.5, (double)config["GlobalUiScale"]!);
        JsonNode plugin = config["DefaultProfile"]!["Plugins"]!["$values"]![0]!;
        Assert.Equal("A", (string)plugin["InternalName"]!);
        Assert.True((bool)plugin["IsEnabled"]!);
    }

    [Fact]
    public void Changes_nothing_when_nothing_is_shared()
    {
        _root.Write(GameDir + "FFXIV.cfg", "character");
        _root.Write(@"Groups\2\GameConfig\FFXIV.cfg", "group");

        Assert.Empty(Prepare(new(1, null, false, false, [new(2, null, false, false)])));
        Assert.Equal("character", _root.Read(GameDir + "FFXIV.cfg"));
        Assert.False(File.Exists(_root.At(DalamudConfig)));
    }

    [Fact]
    public void Accepts_a_group_whose_files_were_never_saved()
    {
        Assert.Empty(Prepare(new(1, null, false, false, [new(2, null, true, true)])));
    }
}
