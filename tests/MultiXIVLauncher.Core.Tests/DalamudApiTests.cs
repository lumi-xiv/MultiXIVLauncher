using MultiXIVLauncher.Core.Dalamud;
using MultiXIVLauncher.Core.Plugins;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>Dalamud only loads the plugins made for its own API level, which is its major version.</summary>
public sealed class DalamudApiTests : IDisposable
{
    private const string Hooks = @"Shared\XIVLauncher\addon\Hooks\";

    private readonly TempRoot _root = new();

    public void Dispose() => _root.Dispose();

    [Fact]
    public void Reads_the_Dalamud_of_the_last_launch_not_the_highest_folder()
    {
        _root.Dalamud("15.0.5.0", "15.0.5.0", "release", new(2026, 12, 20));
        _root.Dalamud("15.0.5.0-85-g2585433d0", "16.0.0.0", "api16", new(2026, 12, 28));

        Assert.Equal(new InstalledDalamud(new(16, 0, 0, 0), "api16"), DalamudApi.Installed(_root.Layout));
    }

    [Fact]
    public void Going_back_to_stable_gives_its_level_back()
    {
        _root.Dalamud("15.0.5.0", "15.0.5.0", "release", new(2026, 12, 28));
        _root.Dalamud("15.0.5.0-85-g2585433d0", "16.0.0.0", "api16", new(2026, 12, 20));

        Assert.Equal(new InstalledDalamud(new(15, 0, 5, 0), "release"), DalamudApi.Installed(_root.Layout));
    }

    [Fact]
    public void Ignores_folders_that_XIVLauncher_did_not_finish()
    {
        _root.Dalamud("15.0.4.3", "15.0.4.3", "release", new(2026, 12, 1));
        _root.Dalamud("dev", "17.0.0.0", "dev", new(2026, 12, 28));
        _root.Write(Hooks + @"16.0.0.0\version.json", "{}");
        _root.Write(Hooks + @"14.0.0.0\Dalamud.dll", "");

        Assert.Equal(15, DalamudApi.InstalledLevel(_root.Layout));
    }

    [Fact]
    public void A_damaged_Dalamud_has_no_known_level()
    {
        _root.Write(Hooks + @"15.0.5.0\version.json", """{ "Track": "release" }""");
        _root.Write(Hooks + @"15.0.5.0\Dalamud.dll", "x");

        Assert.Null(DalamudApi.Installed(_root.Layout));
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("[]")]
    [InlineData("""{ "Track": 1 }""")]
    public void The_level_is_known_even_when_the_branch_is_not(string info)
    {
        _root.Dalamud("15.0.5.0", "15.0.5.0", "release", new(2026, 12, 28));
        _root.Write(Hooks + @"15.0.5.0\version.json", info);

        Assert.Equal(new InstalledDalamud(new(15, 0, 5, 0), null), DalamudApi.Installed(_root.Layout));
    }

    [Fact]
    public void The_level_is_unknown_before_Dalamud_is_installed()
    {
        Assert.Null(DalamudApi.InstalledLevel(_root.Layout));
        _root.Folder(Hooks);
        Assert.Null(DalamudApi.InstalledLevel(_root.Layout));
    }

    [Theory]
    [InlineData(15, 15, true)]
    [InlineData(14, 15, false)]
    [InlineData(16, 15, false)]
    [InlineData(0, 15, true)]
    [InlineData(14, null, true)]
    public void Only_a_plugin_of_the_same_level_is_loaded(int plugin, int? dalamud, bool loaded)
    {
        // 0: the plugin does not tell. No Dalamud yet: nothing to compare with.
        Assert.Equal(loaded, DalamudApi.CanLoad(plugin, dalamud));
    }

    [Fact]
    public void An_installed_plugin_tells_its_level()
    {
        _root.Write(@"Shared\XIVLauncher\installedPlugins\A\1.0.0.0\A.json", """{ "DalamudApiLevel": 14 }""");
        _root.Write(@"Shared\XIVLauncher\installedPlugins\B\1.0.0.0\B.json", """{ "DalamudApiLevel": "15" }""");
        _root.Write(@"Shared\XIVLauncher\installedPlugins\C\1.0.0.0\C.json", """{ "DalamudApiLevel": "x" }""");

        Assert.Equal([14, 15, 0], new PluginStore(_root.Layout).ListInstalled().Select(p => p.DalamudApiLevel));
    }
}
