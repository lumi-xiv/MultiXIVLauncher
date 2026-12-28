using System.Text.Json.Nodes;
using MultiXIVLauncher.Core.Plugins;
using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>Testing builds of plugins: which one is offered, how it is installed, and the way back.</summary>
public sealed class PluginTestingTests : IDisposable
{
    private const string Plugins = @"Shared\XIVLauncher\installedPlugins\";
    private const string Repo = "https://example.test/repo.json";
    private const string Id = "11111111-1111-1111-1111-111111111111";

    private static readonly RemotePlugin Normal = new("A", "Plugin A", "2.0", "Me", null, 15, "https://example.test/a.zip", null, Repo);

    private readonly TempRoot _root = new();
    private readonly PluginStore _store;

    public PluginTestingTests() => _store = new PluginStore(_root.Layout);

    public void Dispose() => _root.Dispose();

    [Theory]
    [InlineData("15", 15)]
    [InlineData("\"15\"", 15)]
    [InlineData("\"x\"", null)]
    [InlineData("null", null)]
    public void Reads_the_testing_build_of_a_repository(string level, int? expected)
    {
        RemotePlugin plugin = Assert.Single(PluginCatalog.Parse($$"""
            [{ "InternalName": "Questionable", "AssemblyVersion": "16.1.0.6", "DownloadLinkInstall": "https://example.test/a.zip", "DalamudApiLevel": "15",
               "TestingAssemblyVersion": "16.2.0.2", "DownloadLinkTesting": "https://example.test/t.zip", "TestingDalamudApiLevel": {{level}} }]
            """, Repo));

        Assert.Equal(("16.2.0.2", expected, "https://example.test/t.zip"), (plugin.TestingVersion, plugin.TestingApiLevel, plugin.TestingDownloadUrl));
        Assert.False(plugin.IsTestingExclusive);
        Assert.False(plugin.IsTesting);
    }

    [Fact]
    public void Reads_that_a_plugin_only_exists_for_testing()
    {
        IReadOnlyList<RemotePlugin> plugins = PluginCatalog.Parse("""
            [{ "InternalName": "A", "AssemblyVersion": "1", "DownloadLinkInstall": "u", "IsTestingExclusive": true },
             { "InternalName": "B", "AssemblyVersion": "1", "DownloadLinkInstall": "u" }]
            """, Repo);

        Assert.Equal([true, false], plugins.Select(p => p.IsTestingExclusive));
        Assert.Null(plugins[1].TestingApiLevel);
    }

    // The normal build is 2.0, for Dalamud 15. A "t" after the installed version: testing build.
    [Theory]
    [InlineData("3.0", 15, null, null, "2.0", PluginAction.Install, true, false)]
    [InlineData("3.0", 15, true, null, "3.0", PluginAction.Install, true, true)]
    [InlineData("3.0", 15, true, "2.0", "3.0", PluginAction.Update, true, true)]
    [InlineData("3.0", 15, false, "3.0t", "2.0", PluginAction.ReturnToNormal, true, false)]
    [InlineData("3.0", 15, null, "3.0t", "3.0", PluginAction.UpToDate, true, true)]
    [InlineData(null, null, false, "3.0t", "2.0", PluginAction.ReturnToNormal, false, false)]
    [InlineData("2.0", 15, true, "1.0t", "2.0", PluginAction.Update, true, true)]
    [InlineData("2.0", 15, null, null, "2.0", PluginAction.Install, false, false)]
    [InlineData("1.0", 15, null, null, "2.0", PluginAction.Install, false, false)]
    [InlineData("3.0", 16, null, null, "2.0", PluginAction.Install, false, false)]
    [InlineData("3.0", null, null, null, "2.0", PluginAction.Install, false, false)]
    [InlineData("3.0", 16, true, "2.5t", "2.0", PluginAction.UpToDate, true, true)]
    [InlineData("3.0", 15, false, "2.5", "2.0", PluginAction.UpToDate, true, false)]
    [InlineData("not a version", 15, true, null, "2.0", PluginAction.Install, true, true)]
    public void Offers_the_right_build(string? testing, int? level, bool? choice, string? installed, string offered, PluginAction action, bool shown, bool chosen)
    {
        PluginOffer offer = PluginOffer.For(WithTesting(Normal, testing, level), Installed(installed), choice, 15);

        Assert.Equal((offered, action, shown, chosen), (offer.Release.Version, offer.Action, offer.ShowTestingChoice, offer.TestingChosen));
        Assert.Equal(offered == "3.0", offer.Release.IsTesting);
        Assert.Equal(offered == "3.0" ? "https://example.test/t.zip" : "https://example.test/a.zip", offer.Release.DownloadUrl);
    }

    [Fact]
    public void A_testing_build_can_be_ready_before_the_normal_one()
    {
        RemotePlugin plugin = WithTesting(Normal with { DalamudApiLevel = 14 }, "3.0", 15);

        PluginOffer unticked = PluginOffer.For(plugin, null, null, 15);
        PluginOffer ticked = PluginOffer.For(plugin, null, true, 15);

        Assert.Equal((PluginAction.Incompatible, true), (unticked.Action, unticked.ShowTestingChoice));
        Assert.Equal((PluginAction.Install, 15), (ticked.Action, ticked.Release.DalamudApiLevel));
    }

    [Theory]
    [InlineData(15, PluginAction.Install)]
    [InlineData(7, PluginAction.Incompatible)]
    public void A_plugin_that_only_exists_for_testing_has_no_choice(int level, PluginAction action)
    {
        PluginOffer offer = PluginOffer.For(WithTesting(Normal, "2.0", level) with { IsTestingExclusive = true }, null, null, 15);

        Assert.Equal((action, false, true), (offer.Action, offer.ShowTestingChoice, offer.Release.IsTesting));
        Assert.Equal("https://example.test/t.zip", offer.Release.DownloadUrl);
    }

    [Fact]
    public void Before_the_first_Dalamud_any_level_will_do()
    {
        Assert.Equal("3.0", PluginOffer.For(WithTesting(Normal, "3.0", 16), null, true, null).Release.Version);
    }

    [Fact]
    public void A_testing_build_is_marked_as_Dalamud_does()
    {
        InstalledPlugin installed = Install("3.0.0.0", testing: true);

        Assert.True(installed.IsTesting);
        Assert.Equal([installed], _store.ListInstalled());
        Assert.True((bool)Manifest("3.0.0.0")["Testing"]!);

        Assert.False(Install("4.0.0.0", testing: false).IsTesting);
        Assert.False(Manifest("4.0.0.0").ContainsKey("Testing"));
        Assert.False(Assert.Single(_store.ListInstalled()).IsTesting);
    }

    [Fact]
    public void Going_back_removes_the_higher_builds_and_keeps_the_plugin_id()
    {
        Install("1.0.0.0", testing: false);
        InstalledPlugin testing = Install("3.0.0.0", testing: true);

        InstalledPlugin normal = _store.ReturnToNormal(Zip("A", "2.0.0.0"), Normal);

        Assert.Equal(("2.0.0.0", testing.WorkingPluginId, false), (normal.Version, normal.WorkingPluginId, normal.IsTesting));
        Assert.Equal([normal], _store.ListInstalled());
        Assert.Equal(["1.0.0.0", "2.0.0.0"], Folders());
        AssertNoTemporaryFolder();
    }

    [Fact]
    public void Going_back_with_a_bad_download_changes_nothing()
    {
        InstalledPlugin testing = Install("3.0.0.0", testing: true);

        Assert.Throws<IOException>(() => _store.ReturnToNormal(TempRoot.Zip(("A.json", """{ "InternalName": "B" }""")), Normal));

        Assert.Equal([testing], _store.ListInstalled());
        AssertNoTemporaryFolder();
    }

    [Fact]
    public async Task Waits_for_a_program_that_looks_at_the_new_files()
    {
        // An antivirus or the search index opens new files for a moment, which blocks the move of their folder.
        string dir = _root.Folder("new");
        FileStream scan = File.Create(_root.At(@"new\a.dll"));
        Task end = Task.Delay(300, TestContext.Current.CancellationToken).ContinueWith(_ => scan.Dispose(), TaskScheduler.Default);

        FsUtil.MoveDirectory(dir, _root.At("moved"));

        await end;
        Assert.True(File.Exists(_root.At(@"moved\a.dll")));
    }

    [Fact]
    public void Going_back_while_the_plugin_is_in_use_keeps_it_whole()
    {
        InstalledPlugin testing = Install("3.0.0.0", testing: true);

        using (File.OpenRead(_root.At(Plugins + @"A\3.0.0.0\A.dll")))
            Assert.ThrowsAny<IOException>(() => _store.ReturnToNormal(Zip("A", "2.0.0.0"), Normal));

        Assert.Equal([testing], _store.ListInstalled());
        Assert.Equal(2, Directory.GetFiles(_root.At(Plugins + @"A\3.0.0.0")).Length);
    }

    private static RemotePlugin WithTesting(RemotePlugin plugin, string? version, int? level) =>
        plugin with { TestingVersion = version, TestingApiLevel = level, TestingDownloadUrl = version is null ? null : "https://example.test/t.zip" };

    private static InstalledPlugin? Installed(string? version) => version is null ? null
        : new("A", "Plugin A", version.TrimEnd('t'), Guid.Parse(Id), null) { IsTesting = version.EndsWith('t') };

    private static MemoryStream Zip(string name, string version) => TempRoot.Zip(
        (name + ".json", new JsonObject { ["InternalName"] = name, ["Name"] = "Plugin " + name, ["AssemblyVersion"] = version }.ToJsonString()),
        (name + ".dll", version));

    private InstalledPlugin Install(string version, bool testing) => _store.InstallFromZip(Zip("A", version), Normal with { IsTesting = testing });

    private JsonObject Manifest(string version) => JsonNode.Parse(_root.Read(Plugins + $@"A\{version}\A.json"))!.AsObject();

    private IEnumerable<string?> Folders() => Directory.GetDirectories(_root.At(Plugins + "A")).Select(Path.GetFileName).Order();

    private void AssertNoTemporaryFolder() => Assert.Empty(Directory.GetDirectories(_root.At("Shared"), ".tmp-*"));
}
