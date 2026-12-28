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
    public void Reads_the_level_of_the_newest_Dalamud()
    {
        _root.Write(Hooks + @"9.0.0.1\Dalamud.dll", "");
        _root.Write(Hooks + @"15.0.4.3\Dalamud.dll", "");
        _root.Folder(Hooks + "16.0.0.0");
        _root.Write(Hooks + @"dev\Dalamud.dll", "");

        Assert.Equal(15, DalamudApi.InstalledLevel(_root.Layout));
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
