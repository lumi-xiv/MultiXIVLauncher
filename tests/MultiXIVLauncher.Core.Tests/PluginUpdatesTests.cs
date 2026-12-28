using MultiXIVLauncher.Core.Dalamud;
using MultiXIVLauncher.Core.Plugins;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>Which plugins are updated before a launch, and to which version. Added after 4.0.0.</summary>
public sealed class PluginUpdatesTests : IDisposable
{
    private const string First = "https://first.test/repo.json";
    private const string Second = "https://second.test/repo.json";
    private const string Id = "11111111-1111-1111-1111-111111111111";
    private const string Config = "dalamudConfig.json";

    private static readonly Version Dalamud = new(15, 0, 5, 0);

    private readonly TempRoot _root = new();

    public void Dispose() => _root.Dispose();

    private static InstalledPlugin Installed(string version = "1.0", string? repo = First, bool testing = false) =>
        new("A", "A", version, Guid.Parse(Id), null) { Repository = repo, IsTesting = testing };

    private static RemotePlugin Offer(string version, string repo = First, int level = 15, string? minimum = null, string? testing = null) =>
        new("A", "A", version, null, null, level, "https://x.test/a.zip", null, repo)
        {
            MinimumDalamudVersion = minimum == null ? null : Version.Parse(minimum),
            TestingVersion = testing,
            TestingApiLevel = testing == null ? null : 15,
            TestingDownloadUrl = testing == null ? null : "https://x.test/a-testing.zip"
        };

    private static RepositoryAnswer Answer(string repo, params RemotePlugin[] plugins) => new(repo, plugins, null);

    /// <summary>The version chosen for A, followed by "testing" for a testing build, or null when it stays as it is.</summary>
    private static string? Choose(InstalledPlugin installed, bool? choice, params RepositoryAnswer[] answers)
    {
        Dictionary<string, bool> testing = choice is bool chosen ? new() { ["A"] = chosen } : [];
        PluginUpdate? update = PluginUpdates.Choose([installed], answers, testing, Dalamud).SingleOrDefault();
        Assert.True(update == null || update.Installed == installed);
        return update == null ? null : update.Release.Version + (update.Release.IsTesting ? " testing" : "");
    }

    [Theory]
    [InlineData("2.0", "2.0")]
    [InlineData("1.0", null)]
    [InlineData("0.9", null)]
    public void Only_a_newer_version_is_an_update(string offered, string? expected)
    {
        Assert.Equal(expected, Choose(Installed(), null, Answer(First, Offer(offered))));
    }

    [Fact]
    public void It_only_comes_from_the_repository_of_the_plugin()
    {
        RepositoryAnswer other = Answer(Second, Offer("3.0", Second));

        Assert.Null(Choose(Installed(), null, Answer(First, Offer("1.0")), other));
        Assert.Null(Choose(Installed(), null, new RepositoryAnswer(First, [], "down"), other));
        Assert.Equal("3.0", Choose(Installed(repo: PluginStore.OfficialMarker), null, Answer(PluginCatalog.OfficialRepoUrl, Offer("3.0", PluginCatalog.OfficialRepoUrl))));
    }

    [Theory]
    [InlineData(16, null, null)]
    [InlineData(14, null, null)]
    [InlineData(0, null, null)] // does not tell its level: too uncertain without asking the user
    [InlineData(15, "15.0.6.0", null)]
    [InlineData(15, "15.0.5.0", "2.0")]
    public void Dalamud_must_be_able_to_load_it(int level, string? minimum, string? expected)
    {
        Assert.Equal(expected, Choose(Installed(), null, Answer(First, Offer("2.0", level: level, minimum: minimum))));
    }

    [Fact]
    public void It_follows_the_testing_choice()
    {
        RepositoryAnswer answer = Answer(First, Offer("2.0", testing: "3.0"));

        Assert.Equal("2.0", Choose(Installed(), null, answer));
        Assert.Equal("3.0 testing", Choose(Installed(), true, answer));
        Assert.Equal("3.0 testing", Choose(Installed("1.5", testing: true), null, answer));
        Assert.Equal("2.0", Choose(Installed("1.5", testing: true), false, answer));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    public void It_never_goes_back_from_a_testing_version(bool? choice)
    {
        Assert.Null(Choose(Installed("3.0", testing: true), choice, Answer(First, Offer("2.0", testing: "3.0"))));
    }

    [Fact]
    public void A_plugin_that_becomes_testing_only_waits_for_the_choice_of_the_user()
    {
        RepositoryAnswer answer = Answer(First, Offer("2.0", testing: "2.0") with { IsTestingExclusive = true });

        Assert.Null(Choose(Installed(), null, answer));
        Assert.Null(Choose(Installed(), false, answer));
        Assert.Equal("2.0 testing", Choose(Installed(), true, answer));
        Assert.Equal("2.0 testing", Choose(Installed("1.5", testing: true), null, answer));
    }

    [Fact]
    public void A_plugin_listed_twice_is_updated_once_to_the_highest()
    {
        Assert.Equal("2.1", Choose(Installed(), null, Answer(First, Offer("2.0"), Offer("2.1"), Offer("1.9"))));
    }

    [Fact]
    public void Some_plugins_are_never_updated()
    {
        HashSet<Guid> never = [Guid.Parse(Id)];
        InstalledPlugin noId = Installed() with { WorkingPluginId = Guid.Empty };

        Assert.Single(PluginUpdates.Candidates([Installed()], new HashSet<Guid>()));
        Assert.Single(PluginUpdates.Candidates([Installed(repo: PluginStore.OfficialMarker)], new HashSet<Guid>()));
        Assert.Single(PluginUpdates.Candidates([noId], never));
        Assert.Empty(PluginUpdates.Candidates([Installed()], never));
        Assert.Empty(PluginUpdates.Candidates([Installed() with { ScheduledForDeletion = true }], new HashSet<Guid>()));
        Assert.Empty(PluginUpdates.Candidates([Installed(repo: null), Installed(repo: "http://first.test/repo.json"), Installed(repo: "x")], new HashSet<Guid>()));
    }

    [Theory]
    [InlineData("\"15.0.0.0\"", "15.0.0.0")]
    [InlineData("null", null)]
    [InlineData("\"x\"", null)]
    [InlineData("15", null)]
    public void A_repository_can_ask_for_a_minimum_Dalamud(string value, string? expected)
    {
        RemotePlugin plugin = PluginCatalog.Parse($$"""[{"InternalName":"A","AssemblyVersion":"1.0","DownloadLinkInstall":"https://x.test/a.zip","MinimumDalamudVersion":{{value}}}]""", First).Single();

        Assert.Equal(expected, plugin.MinimumDalamudVersion?.ToString());
    }

    [Fact]
    public void An_installed_plugin_tells_when_it_will_be_removed()
    {
        _root.Write(@"Shared\XIVLauncher\installedPlugins\A\1.0\A.json", """{ "ScheduledForDeletion": true }""");
        _root.Write(@"Shared\XIVLauncher\installedPlugins\B\1.0\B.json", """{ "ScheduledForDeletion": false }""");
        _root.Write(@"Shared\XIVLauncher\installedPlugins\C\1.0\C.json", "{}");

        Assert.Equal([true, false, false], new PluginStore(_root.Layout).ListInstalled().Select(p => p.ScheduledForDeletion));
    }

    [Theory]
    [InlineData("""{ "$type": "x", "$values": [ENTRY] }""")]
    [InlineData("[ENTRY]")]
    public void Reads_the_plugins_never_to_update(string list)
    {
        string Entry(string kind) => $$"""{ "WorkingPluginId": "{{Id}}"{{kind}} }""";
        IReadOnlySet<Guid> Read(string entry) => DalamudConfigEditor.NeverUpdated(_root.Write(Config, $$"""{ "PluginAutoUpdatePreferences": {{list.Replace("ENTRY", entry)}} }"""));

        Assert.Equal([Guid.Parse(Id)], Read(Entry(""", "Kind": 0""")));
        Assert.Empty(Read(Entry(""", "Kind": 1""")));
        Assert.Empty(Read(Entry("")));
        Assert.Empty(Read("""{ "WorkingPluginId": "x", "Kind": 0 }, 3, null"""));
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{ "PluginAutoUpdatePreferences": null }""")]
    public void Unreadable_preferences_forbid_nothing(string config)
    {
        Assert.Empty(DalamudConfigEditor.NeverUpdated(_root.Write(Config, config)));
        Assert.Empty(DalamudConfigEditor.NeverUpdated(_root.At("missing.json")));
    }
}
