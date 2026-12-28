using MultiXIVLauncher.Core.Plugins;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>Plugins a downloaded preset relies on, and that the launcher does not install by itself.</summary>
public sealed class PresetPluginsTests : IDisposable
{
    private const string Installed = @"Shared\XIVLauncher\installedPlugins\";
    private const string Preset = @"download\AppData\Roaming\XIVLauncher\installedPlugins\";

    private readonly TempRoot _root = new();
    private readonly PluginStore _store;

    public PresetPluginsTests() => _store = new PluginStore(_root.Layout);

    public void Dispose() => _root.Dispose();

    [Fact]
    public void Names_the_plugins_of_a_preset_that_are_not_installed()
    {
        _root.Write(Preset + @"MidiBard2\3.2.1.3\MidiBard2.json", """{ "Name": "MidiBard 2" }""");
        _root.Write(Preset + @"Lifestream\2.5.2.10\Lifestream.json", "{}");
        _root.Write(@"download\AppData\XIVLauncher\installedPlugins\OldLayout\1.0.0.0\OldLayout.json", "{}");
        _root.Write(Installed + @"Lifestream\2.6.0.0\Lifestream.json", "{}");

        Assert.Equal(["MidiBard 2", "OldLayout"], _store.MissingPlugins(_root.At("download")));
    }

    [Fact]
    public void Names_nothing_for_a_preset_without_plugins()
    {
        Assert.Empty(_store.MissingPlugins(_root.Folder("download")));
    }
}
