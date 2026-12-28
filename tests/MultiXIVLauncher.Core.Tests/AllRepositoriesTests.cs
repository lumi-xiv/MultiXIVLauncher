using System.Net;
using MultiXIVLauncher.Core.Plugins;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>"All repositories" on the Plugins page. Added after 3.0.2.</summary>
public class AllRepositoriesTests
{
    private const string Official = PluginCatalog.OfficialRepoUrl;
    private const string First = "https://first.test/repo.json";
    private const string Second = "https://second.test/repo.json";

    private static RemotePlugin Plugin(string name, string repo, int level = 15) =>
        new(name, name, "2.0", null, null, level, "https://x.test/a.zip", null, repo);

    private static RepositoryAnswer Answer(string repo, params string[] names) => new(repo, names.Select(n => Plugin(n, repo)).ToList(), null);

    private static RepositoryAnswer NoAnswer(string repo) => new(repo, [], "down");

    private static InstalledPlugin Installed(string name, string? repo) => new(name, name, "1.0", Guid.Empty, null) { Repository = repo };

    private static IEnumerable<string> Merge(InstalledPlugin[] installed, params RepositoryAnswer[] answers) =>
        AllRepositories.Merge(answers, installed, 15).Select(p => p.InternalName + " " + AllRepositories.ShortName(p.RepoUrl));

    [Fact]
    public void Plugins_of_every_repository_are_sorted_together()
    {
        Assert.Equal(["a second.test/repo", "B first.test/repo", "c second.test/repo"], Merge([], Answer(First, "B"), Answer(Second, "c", "a")));
    }

    [Fact]
    public void A_plugin_found_twice_comes_from_the_first_repository()
    {
        Assert.Equal(["A first.test/repo"], Merge([], Answer(First, "A"), Answer(Second, "A")));
    }

    [Fact]
    public void One_that_Dalamud_can_load_is_preferred()
    {
        RepositoryAnswer old = new(First, [Plugin("A", First, level: 14)], null);

        Assert.Equal(["A second.test/repo"], Merge([], old, Answer(Second, "A")));
        Assert.Equal(["A first.test/repo"], Merge([], old));
    }

    [Fact]
    public void An_installed_plugin_stays_with_its_own_repository()
    {
        Assert.Equal(["A second.test/repo"], Merge([Installed("A", Second)], Answer(First, "A"), Answer(Second, "A")));
        Assert.Equal(["A first.test/repo"], Merge([Installed("A", First)], new RepositoryAnswer(First, [Plugin("A", First, level: 14)], null), Answer(Second, "A")));
    }

    [Fact]
    public void An_official_plugin_too()
    {
        RemotePlugin only = Assert.Single(AllRepositories.Merge([Answer(First, "A"), Answer(Official, "A")], [Installed("A", "OFFICIAL")], 15));

        Assert.Equal(Official, only.RepoUrl);
    }

    [Theory]
    [InlineData(Second)]
    [InlineData("OFFICIAL")]
    public void No_other_repository_updates_it_while_its_own_does_not_answer(string own)
    {
        Assert.Equal(["B first.test/repo"], Merge([Installed("A", own)], Answer(First, "A", "B"), NoAnswer(own == "OFFICIAL" ? Official : own)));
    }

    [Theory]
    [InlineData(Second)] // no longer lists it
    [InlineData("https://unknown.test/repo.json")]
    [InlineData(null)]
    public void One_whose_repository_no_longer_has_it_is_offered_by_the_others(string? own)
    {
        Assert.Equal(["A first.test/repo", "B second.test/repo"], Merge([Installed("A", own)], Answer(First, "A"), Answer(Second, "B")));
    }

    [Theory]
    [InlineData("https://love.puni.sh/ment.json", "love.puni.sh/ment")]
    [InlineData("https://puni.sh/api/repository/croizat", "puni.sh/croizat")]
    [InlineData("https://raw.githubusercontent.com/NightmareXIV/MyDalamudPlugins/main/pluginmaster.json", "github.com/NightmareXIV")]
    [InlineData("https://example.test", "example.test")]
    [InlineData("not an address", "not an address")]
    public void A_repository_has_a_short_name(string url, string expected)
    {
        Assert.Equal(expected, AllRepositories.ShortName(url));
    }

    [Fact]
    public async Task One_that_fails_does_not_hide_the_others()
    {
        PluginCatalog catalog = new(new HttpClient(new FakeServer()));
        string[] urls = [First, "https://missing.test/repo.json", "https://page.test/repo.json", "https://silent.test/repo.json", "http://old.test/repo.json", Second];

        IReadOnlyList<RepositoryAnswer> answers = await AllRepositories.FetchAsync(catalog, urls, TimeSpan.FromMilliseconds(300), TestContext.Current.CancellationToken);

        Assert.Equal(urls, answers.Select(a => a.Url));
        Assert.Equal([First, Second], answers.Where(a => a.Error == null).Select(a => a.Url));
        Assert.Equal([First, Second], answers.SelectMany(a => a.Plugins).Select(p => p.RepoUrl));
        Assert.Contains("No answer", answers[3].Error);
    }

    private sealed class FakeServer : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            switch (request.RequestUri!.Host)
            {
                case "missing.test":
                    return new(HttpStatusCode.NotFound);
                case "page.test":
                    return new(HttpStatusCode.OK) { Content = new StringContent("<html>") };
                case "silent.test":
                    await Task.Delay(Timeout.Infinite, cancellationToken);
                    break;
            }
            return new(HttpStatusCode.OK) { Content = new StringContent("""[{"InternalName":"A","AssemblyVersion":"1.0","DownloadLinkInstall":"https://x.test/a.zip"}]""") };
        }
    }
}
