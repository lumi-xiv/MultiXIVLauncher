using System.Text.Json.Nodes;
using MultiXIVLauncher.Core.Plugins;

namespace MultiXIVLauncher.Core.Tests;

public sealed class PluginStoreTests : IDisposable
{
    private const string Plugins = @"Shared\XIVLauncher\installedPlugins\";
    private const string Repo = "https://example.test/repo.json";
    private const string Id = "11111111-1111-1111-1111-111111111111";

    private readonly TempRoot _root = new();
    private readonly PluginStore _store;

    public PluginStoreTests() => _store = new PluginStore(_root.Layout);

    public void Dispose() => _root.Dispose();

    private static RemotePlugin Remote(string name, string repo = Repo, string? channel = null) =>
        new(name, "Plugin " + name, "9.9.9.9", null, null, 15, "https://example.test/a.zip", channel, repo);

    private static string Manifest(string name, string version) =>
        new JsonObject { ["InternalName"] = name, ["Name"] = "Plugin " + name, ["Author"] = "Me", ["AssemblyVersion"] = version }.ToJsonString();

    private InstalledPlugin Install(string name, string version, string repo = Repo, string? channel = null) =>
        _store.InstallFromZip(TempRoot.Zip((name + ".json", Manifest(name, version)), (name + ".dll", version), ("lib/dep.dll", "dep")),
            Remote(name, repo, channel));

    private void AssertNoTemporaryFolder() => Assert.Empty(Directory.GetDirectories(_root.At("Shared"), ".tmp-*"));

    [Fact]
    public void Lists_nothing_before_the_first_plugin()
    {
        Assert.Empty(_store.ListInstalled());
    }

    [Fact]
    public void Lists_the_highest_version_that_has_a_manifest()
    {
        _root.Write(Plugins + @"A\9.0.0.0\A.json", Manifest("A", "9.0.0.0"));
        _root.Write(Plugins + @"A\10.0.0.0\A.json", $$"""{ "Name": "Ten", "AssemblyVersion": "10.0.0.0", "WorkingPluginId": "{{Id}}", "Author": "Me" }""");
        _root.Folder(Plugins + @"A\11.0.0.0");

        Assert.Equal([new("A", "Ten", "10.0.0.0", Guid.Parse(Id), "Me")], _store.ListInstalled());
    }

    [Fact]
    public void Lists_plugins_by_name_and_fills_in_what_the_manifest_lacks()
    {
        _root.Write(Plugins + @"zeta\1.0.0.0\zeta.json", "{}");
        _root.Write(Plugins + @"B\1.0.0.0\B.json", """{ "Name": "alpha" }""");
        _root.Write(Plugins + @"Broken\1.0.0.0\Broken.json", "{ not json");
        _root.Folder(Plugins + "Empty");

        Assert.Equal([new("B", "alpha", "1.0.0.0", Guid.Empty, null), new("zeta", "zeta", "1.0.0.0", Guid.Empty, null)], _store.ListInstalled());
    }

    [Fact]
    public void Installs_the_files_and_completes_the_manifest()
    {
        InstalledPlugin installed = Install("A", "1.0.0.0", channel: "testing-live");

        Assert.Equal(("A", "Plugin A", "1.0.0.0", "Me"), (installed.InternalName, installed.Name, installed.Version, installed.Author));
        Assert.NotEqual(Guid.Empty, installed.WorkingPluginId);
        Assert.Equal([installed], _store.ListInstalled());
        Assert.Equal("1.0.0.0", _root.Read(Plugins + @"A\1.0.0.0\A.dll"));
        Assert.Equal("dep", _root.Read(Plugins + @"A\1.0.0.0\lib\dep.dll"));
        JsonNode manifest = JsonNode.Parse(_root.Read(Plugins + @"A\1.0.0.0\A.json"))!;
        Assert.Equal(Repo, (string)manifest["InstalledFromUrl"]!);
        Assert.Equal("testing-live", (string)manifest["_Dip17Channel"]!);
        AssertNoTemporaryFolder();
    }

    [Fact]
    public void Marks_a_plugin_of_the_official_repository_as_Dalamud_does()
    {
        Install("A", "1.0.0.0", "https://kamori.goats.dev/Plugin/PluginMaster");

        Assert.Equal("OFFICIAL", (string)JsonNode.Parse(_root.Read(Plugins + @"A\1.0.0.0\A.json"))!["InstalledFromUrl"]!);
    }

    [Fact]
    public void An_update_keeps_the_plugin_id_and_the_previous_version()
    {
        InstalledPlugin first = Install("A", "1.0.0.0");
        InstalledPlugin second = Install("A", "2.0.0.0");

        Assert.Equal(first.WorkingPluginId, second.WorkingPluginId);
        Assert.Equal([second], _store.ListInstalled());
        Assert.True(Directory.Exists(_root.At(Plugins + @"A\1.0.0.0")));
    }

    [Fact]
    public void Installing_the_same_version_again_replaces_its_files()
    {
        Install("A", "1.0.0.0");
        _root.Write(Plugins + @"A\1.0.0.0\leftover.dll", "old");

        Install("A", "1.0.0.0");

        Assert.False(File.Exists(_root.At(Plugins + @"A\1.0.0.0\leftover.dll")));
    }

    [Fact]
    public void Uses_the_version_of_the_repository_when_the_manifest_has_none()
    {
        Assert.Equal("9.9.9.9", _store.InstallFromZip(TempRoot.Zip(("A.json", """{ "InternalName": "A" }""")), Remote("A")).Version);
    }

    [Theory]
    [InlineData("../evil.txt", """{ "InternalName": "A" }""")]
    [InlineData("A.json", """{ "InternalName": "B" }""")]
    [InlineData("other.json", """{ "InternalName": "A" }""")]
    public void Refuses_a_bad_archive_and_leaves_nothing_behind(string entry, string content)
    {
        Assert.Throws<IOException>(() => _store.InstallFromZip(TempRoot.Zip((entry, content)), Remote("A")));

        Assert.False(File.Exists(_root.At(@"Shared\evil.txt")));
        Assert.Empty(_store.ListInstalled());
        AssertNoTemporaryFolder();
    }

    [Fact, Trait("Known defect", "plugin paths")]
    public void A_version_that_is_a_path_replaces_a_folder_outside_the_plugins()
    {
        _root.Write(@"Characters\1\precious.txt", "x");

        Install("A", @"..\..\..\..\Characters");

        Assert.False(Directory.Exists(_root.At(@"Characters\1")));
        Assert.True(File.Exists(_root.At(@"Characters\A.dll")));
    }

    [Fact, Trait("Known defect", "plugin paths")]
    public void A_plugin_named_dot_dot_replaces_another_shared_folder()
    {
        _root.Write(@"Shared\XIVLauncher\addon\precious.txt", "x");

        _store.InstallFromZip(TempRoot.Zip(("...json", Manifest("..", "addon"))), Remote(".."));

        Assert.False(File.Exists(_root.At(@"Shared\XIVLauncher\addon\precious.txt")));
    }

    [Fact]
    public void Uninstalls_every_version_of_one_plugin()
    {
        Install("A", "1.0.0.0");
        Install("A", "2.0.0.0");
        InstalledPlugin other = Install("B", "1.0.0.0");

        _store.Uninstall("A");

        Assert.False(Directory.Exists(_root.At(Plugins + "A")));
        Assert.Equal([other], _store.ListInstalled());
    }

    [Theory]
    [InlineData("..")]
    [InlineData(@"..\addon")]
    [InlineData("../addon")]
    public void Uninstall_ignores_a_name_that_is_a_path(string name)
    {
        Install("A", "1.0.0.0");
        _root.Write(@"Shared\XIVLauncher\addon\precious.txt", "x");

        _store.Uninstall(name);

        Assert.Single(_store.ListInstalled());
        Assert.True(File.Exists(_root.At(@"Shared\XIVLauncher\addon\precious.txt")));
    }

    [Theory, Trait("Known defect", "plugin paths")]
    [InlineData("")]
    [InlineData(".")]
    public void Uninstalling_an_empty_name_removes_every_plugin(string name)
    {
        Install("A", "1.0.0.0");

        _store.Uninstall(name);

        Assert.False(Directory.Exists(_root.At(Plugins)));
    }
}
