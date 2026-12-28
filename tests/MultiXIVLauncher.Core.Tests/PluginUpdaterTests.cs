using System.Collections.Concurrent;
using System.Net;
using MultiXIVLauncher.Core.Plugins;
using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>Installs the updates before the first game. Added after 4.0.0.</summary>
public sealed class PluginUpdaterTests : IDisposable
{
    private const string First = "https://first.test/repo.json";
    private const string Second = "https://second.test/repo.json";
    private const string Id = "11111111-1111-1111-1111-111111111111";

    private readonly TempRoot _root = new();
    private readonly FakeServer _server = new();
    private readonly List<string> _progress = [];
    private readonly List<string> _log = [];
    private readonly List<string> _warnings = [];
    private Version? _dalamud = new(15, 0, 5, 0);
    private Func<bool> _gameOpen = () => false;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _root.Dispose();

    private void Install(string name, string version, string repo = First) =>
        _root.Write($@"Shared\XIVLauncher\installedPlugins\{name}\{version}\{name}.json",
            $$"""{ "InternalName": "{{name}}", "AssemblyVersion": "{{version}}", "WorkingPluginId": "{{Id}}", "InstalledFromUrl": "{{repo}}" }""");

    /// <summary>Puts plugins in a repository, in version 2.0, each with its archive.</summary>
    private void Offer(string repo, params string[] names)
    {
        _server.Answers[repo] = Text("[" + string.Join(",", names.Select(n =>
            $$"""{ "InternalName": "{{n}}", "AssemblyVersion": "2.0", "DalamudApiLevel": 15, "DownloadLinkInstall": "https://files.test/{{n}}" }""")) + "]");
        foreach (string name in names)
            Archive(name, $$"""{ "InternalName": "{{name}}", "AssemblyVersion": "2.0", "DalamudApiLevel": 15 }""");
    }

    private void Archive(string name, string manifest) => Archive(name, (name + ".json", manifest), (name + ".dll", "new"));

    private void Archive(string name, params (string, string)[] files)
    {
        byte[] zip = TempRoot.Zip(files).ToArray();
        _server.Answers["https://files.test/" + name] = _ => Task.FromResult<HttpContent>(new ByteArrayContent(zip));
    }

    private static Func<CancellationToken, Task<HttpContent>> Text(string text) => _ => Task.FromResult<HttpContent>(new StringContent(text));

    private static async Task<HttpContent> Never(CancellationToken ct)
    {
        await Task.Delay(Timeout.Infinite, ct);
        throw new InvalidOperationException();
    }

    private Task Run(CancellationToken ct, TimeSpan? download = null, TimeSpan? total = null) =>
        new PluginUpdater(_root.Layout, new PluginStore(_root.Layout), new PluginCatalog(new HttpClient(_server)))
        {
            RepositoryLimit = TimeSpan.FromSeconds(1),
            DownloadLimit = download ?? TimeSpan.FromSeconds(30),
            TotalLimit = total ?? TimeSpan.FromSeconds(60),
            GameOpen = () => _gameOpen(),
            Updating = (update, position, count) => _progress.Add($"{update.Installed.Name} {position}/{count}"),
            Log = _log.Add,
            Warn = _warnings.Add
        }.RunAsync(_ => Task.FromResult(_dalamud), new Dictionary<string, bool>(), new HashSet<Guid>(), ct);

    private string Versions() => string.Join(" ", new PluginStore(_root.Layout).ListInstalled().Select(p => p.InternalName + p.Version));

    private void AssertNothingLeftBehind() => Assert.Empty(Directory.GetDirectories(_root.At("Shared"), ".tmp-*"));

    [Fact]
    public async Task Installs_every_update_and_tells_which_one()
    {
        Install("A", "1.0"); Install("B", "1.5", Second); Install("C", "2.0");
        Offer(First, "A", "C", "NotInstalled"); Offer(Second, "B");

        await Run(Token);

        Assert.Equal("A2.0 B2.0 C2.0", Versions());
        Assert.Equal(["A 1/2", "B 2/2"], _progress);
        Assert.Equal(2, _log.Count);
        Assert.Empty(_warnings);
        Assert.All(new PluginStore(_root.Layout).ListInstalled(), p => Assert.Equal(Guid.Parse(Id), p.WorkingPluginId));
        AssertNothingLeftBehind();
    }

    [Fact]
    public async Task Asks_nothing_when_nothing_can_be_updated()
    {
        await Run(Token);
        Install("A", "1.0", "http://plain.test/repo.json");
        await Run(Token);

        Assert.Empty(_server.Requests);
    }

    [Fact]
    public async Task Says_in_the_log_that_there_was_nothing_to_do()
    {
        Install("A", "2.0"); Offer(First, "A");

        await Run(Token);

        Assert.Equal(["No plugin update found (1 checked)."], _log);
        Assert.Empty(_progress);
    }

    [Fact]
    public async Task A_repository_that_fails_does_not_stop_the_others()
    {
        Install("A", "1.0"); Install("B", "1.0", Second);
        _server.Answers[First] = Never;
        Offer(Second, "B");

        await Run(Token);

        Assert.Equal("A1.0 B2.0", Versions());
        Assert.Contains("first.test", Assert.Single(_warnings));
    }

    [Fact]
    public async Task Without_a_known_Dalamud_nothing_is_downloaded()
    {
        _dalamud = null;
        Install("A", "1.0"); Offer(First, "A");

        await Run(Token);

        Assert.Equal("A1.0", Versions());
        Assert.DoesNotContain(_server.Requests, r => r.Contains("files.test"));
        Assert.Single(_log);
    }

    [Theory]
    [InlineData("""{ "InternalName": "Other", "AssemblyVersion": "2.0" }""")]
    [InlineData("""{ "InternalName": "A", "AssemblyVersion": "2.0", "MinimumDalamudVersion": "15.0.6.0" }""")]
    [InlineData("""{ "InternalName": "A", "AssemblyVersion": "2.0", "DalamudApiLevel": 16 }""")]
    [InlineData("""{ "InternalName": "A", "AssemblyVersion": "1.0" }""")] // not what the repository announced
    [InlineData("""{ "InternalName": "A", "AssemblyVersion": "0.9" }""")]
    [InlineData("""{ "InternalName": "A", "AssemblyVersion": "1.5" }""")]
    [InlineData("""{ "InternalName": "A", "AssemblyVersion": "3.0" }""")]
    [InlineData("""{ "InternalName": "A" }""")]
    [InlineData("{ not json")]
    [InlineData("[]")]
    public async Task An_archive_that_Dalamud_would_not_load_is_refused(string manifest)
    {
        Install("A", "1.0"); Install("B", "1.0");
        Offer(First, "A", "B");
        Archive("A", manifest);

        await Run(Token);

        Assert.Equal("A1.0 B2.0", Versions());
        Assert.Equal("1.0", Path.GetFileName(Assert.Single(Directory.GetDirectories(_root.At(@"Shared\XIVLauncher\installedPlugins\A")))));
        Assert.False(File.Exists(_root.At(@"Shared\XIVLauncher\installedPlugins\A\1.0\A.dll")), "the installed version was replaced");
        Assert.StartsWith("A ", Assert.Single(_warnings));
        AssertNothingLeftBehind();
    }

    [Fact]
    public async Task An_archive_without_the_plugin_itself_is_refused()
    {
        const string manifest = """{ "InternalName": "A", "AssemblyVersion": "2.0" }""";
        Install("A", "1.0"); Offer(First, "A");

        // Dalamud would remove this version, and the working one with it.
        Archive("A", ("A.json", manifest), ("bin/A.dll", "new"));
        await Run(Token);
        // With another case, Windows finds the manifest but the checks would not.
        Archive("A", ("a.json", manifest), ("A.dll", "new"));
        await Run(Token);

        Assert.Equal("A1.0", Versions());
        Assert.Equal(2, _warnings.Count);
    }

    [Fact]
    public async Task An_archive_may_leave_out_its_level()
    {
        Install("A", "1.0"); Offer(First, "A");
        Archive("A", """{ "InternalName": "A", "AssemblyVersion": "2.0" }""");

        await Run(Token);

        Assert.Equal("A2.0", Versions());
    }

    [Fact]
    public async Task A_damaged_download_is_refused()
    {
        Install("A", "1.0"); Install("B", "1.0"); Offer(First, "A", "B");
        _server.Answers["https://files.test/A"] = Text("<html>");

        await Run(Token);

        Assert.Equal("A1.0 B2.0", Versions());
        Assert.Single(_warnings);
    }

    [Fact]
    public async Task A_download_that_takes_too_long_is_left_for_the_next_launch()
    {
        Install("A", "1.0"); Install("B", "1.0"); Offer(First, "A", "B");
        _server.Answers["https://files.test/A"] = Never;

        await Run(Token, download: TimeSpan.FromMilliseconds(300));

        Assert.Equal("A1.0 B2.0", Versions());
        Assert.Single(_warnings);
    }

    [Fact]
    public async Task All_downloads_together_have_a_limit()
    {
        Install("A", "1.0"); Install("B", "1.0"); Install("C", "1.0"); Offer(First, "A", "B", "C");
        _server.Answers["https://files.test/A"] = Never;

        await Run(Token, total: TimeSpan.FromMilliseconds(300));

        Assert.Equal("A1.0 B1.0 C1.0", Versions());
        Assert.DoesNotContain("https://files.test/B", _server.Requests);
        Assert.Contains("A, B, C", Assert.Single(_warnings));
    }

    [Fact]
    public async Task Nothing_is_asked_while_a_game_is_open()
    {
        _gameOpen = () => true;
        Install("A", "1.0"); Offer(First, "A");

        await Run(Token);

        Assert.Equal("A1.0", Versions());
        Assert.Empty(_server.Requests);
        Assert.Contains("a game", Assert.Single(_log));
    }

    [Fact]
    public async Task It_stops_when_a_game_opens_during_a_download()
    {
        Install("A", "1.0"); Install("B", "1.0"); Offer(First, "A", "B");
        _gameOpen = () => _server.Requests.Contains("https://files.test/A");

        await Run(Token);

        Assert.Equal("A1.0 B1.0", Versions());
        Assert.DoesNotContain("https://files.test/B", _server.Requests);
        Assert.Single(_log);
        Assert.Empty(_warnings);
    }

    [Fact]
    public async Task Cancelling_keeps_what_is_done()
    {
        Install("A", "1.0"); Install("B", "1.0"); Offer(First, "A", "B");
        using CancellationTokenSource user = CancellationTokenSource.CreateLinkedTokenSource(Token);
        _server.Answers["https://files.test/B"] = ct => { user.Cancel(); return Never(ct); };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(user.Token));

        Assert.Equal("A2.0 B1.0", Versions());
        Assert.Empty(_warnings);
        await Run(Token, download: TimeSpan.FromMilliseconds(300)); // the lock is free again
    }

    [Fact]
    public async Task Cancelling_during_the_last_installation_is_not_lost()
    {
        Install("A", "1.0"); Offer(First, "A");
        using CancellationTokenSource user = CancellationTokenSource.CreateLinkedTokenSource(Token);
        _gameOpen = () => { if (_server.Requests.Contains("https://files.test/A")) user.Cancel(); return false; };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(user.Token));

        Assert.Equal("A2.0", Versions());
    }

    [Fact]
    public async Task Two_launchers_download_each_update_once()
    {
        Install("A", "1.0"); Install("B", "1.0"); Offer(First, "A", "B");

        await Task.WhenAll(Run(Token), Run(Token));

        Assert.Equal("A2.0 B2.0", Versions());
        Assert.Equal(["https://files.test/A", "https://files.test/B"], _server.Requests.Where(r => r.Contains("files.test")));
    }

    [Fact]
    public async Task A_lock_makes_the_second_one_wait()
    {
        string path = _root.At(@"Shared\x.lock");
        FileLock first = await FileLock.AcquireAsync(path, Token);
        Task<FileLock> second = FileLock.AcquireAsync(path, Token);
        using CancellationTokenSource impatient = new(TimeSpan.FromMilliseconds(300));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => FileLock.AcquireAsync(path, impatient.Token));
        Assert.False(second.IsCompleted);

        first.Dispose();

        (await second.WaitAsync(TimeSpan.FromSeconds(10), Token)).Dispose();
    }

    [Fact]
    public async Task A_lock_that_cannot_be_made_does_not_wait_for_ever()
    {
        _root.Write("file", "");
        _root.Folder("folder.lock");

        await Assert.ThrowsAnyAsync<IOException>(() => FileLock.AcquireAsync(_root.At(@"file\x.lock"), Token).WaitAsync(TimeSpan.FromSeconds(10), Token));
        await Assert.ThrowsAnyAsync<IOException>(() => FileLock.AcquireAsync(_root.At("not?allowed.lock"), Token).WaitAsync(TimeSpan.FromSeconds(10), Token));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => FileLock.AcquireAsync(_root.At("folder.lock"), Token).WaitAsync(TimeSpan.FromSeconds(10), Token));
    }

    private sealed class FakeServer : HttpMessageHandler
    {
        public ConcurrentDictionary<string, Func<CancellationToken, Task<HttpContent>>> Answers { get; } = new();

        public ConcurrentQueue<string> Requests { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string url = request.RequestUri!.ToString();
            Requests.Enqueue(url);
            return Answers.TryGetValue(url, out var answer)
                ? new(HttpStatusCode.OK) { Content = await answer(cancellationToken) }
                : new(HttpStatusCode.NotFound);
        }
    }
}
