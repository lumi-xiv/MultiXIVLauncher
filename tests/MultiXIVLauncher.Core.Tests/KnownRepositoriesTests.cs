using MultiXIVLauncher.Core.Plugins;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>Repositories offered by the Plugins page. Added after 3.0.2.</summary>
public sealed class KnownRepositoriesTests : IDisposable
{
    private const string First = "https://first.test/repo.json";
    private const string Second = "https://second.test/repo.json";

    private readonly TempRoot _root = new();

    public void Dispose() => _root.Dispose();

    private void Installed(string name, string? from, string version = "1.0.0.0") =>
        _root.Write($@"Shared\XIVLauncher\installedPlugins\{name}\{version}\{name}.json",
            $$"""{"InternalName":"{{name}}","Name":"{{name}}"{{(from == null ? "" : $",\"InstalledFromUrl\":\"{from}\"")}}}""");

    private IReadOnlyList<string> Repositories(params string[] added) =>
        PluginCatalog.Repositories(added, new PluginStore(_root.Layout).ListInstalled());

    [Fact]
    public void Only_the_official_one_without_any_plugin()
    {
        Assert.Equal([PluginCatalog.OfficialRepoUrl], Repositories());
    }

    [Fact]
    public void Those_of_the_installed_plugins_follow_those_the_player_added_once_each()
    {
        Installed("A", First);
        Installed("B", Second);
        Installed("C", First);

        Assert.Equal([PluginCatalog.OfficialRepoUrl, Second, First], Repositories(Second));
    }

    [Theory]
    [InlineData("OFFICIAL")]
    [InlineData(PluginCatalog.OfficialRepoUrl)]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("http://old.test/repo.json")] // the page refuses it
    public void Nothing_is_added_for_a_plugin_without_a_usable_repository(string? from)
    {
        Installed("A", from);

        Assert.Equal([PluginCatalog.OfficialRepoUrl], Repositories());
    }

    [Fact]
    public void The_repository_of_the_newest_version_counts()
    {
        Installed("A", First, "1.0.0.0");
        Installed("A", Second, "2.0.0.0");

        Assert.Equal([PluginCatalog.OfficialRepoUrl, Second], Repositories());
    }

    [Fact]
    public void A_plugin_just_installed_brings_its_repository()
    {
        RemotePlugin plugin = PluginCatalog.Parse("""[{"InternalName":"A","Name":"A","AssemblyVersion":"1.0.0.0","DownloadLinkInstall":"https://first.test/a.zip"}]""", First).Single();
        PluginStore store = new(_root.Layout);

        InstalledPlugin installed = store.InstallFromZip(TempRoot.Zip(("A.json", """{"InternalName":"A","Name":"A","AssemblyVersion":"1.0.0.0"}""")), plugin);

        Assert.Equal([installed], store.ListInstalled());
        Assert.Equal([PluginCatalog.OfficialRepoUrl, First], Repositories());
    }
}
