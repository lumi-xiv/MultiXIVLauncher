using System.Net;
using MultiXIVLauncher.Core.Plugins;

namespace MultiXIVLauncher.Core.Tests;

public class PluginCatalogTests
{
    private const string Repo = "https://example.test/repo.json";

    [Fact]
    public void Reads_every_field_of_a_plugin()
    {
        RemotePlugin plugin = Assert.Single(PluginCatalog.Parse("""
            [{ "InternalName": "A", "Name": "Plugin A", "AssemblyVersion": "1.2.3.4", "Author": "Me", "Punchline": "Hi",
               "DalamudApiLevel": 15, "DownloadLinkInstall": "https://example.test/a.zip", "_Dip17Channel": "stable" }]
            """, Repo));

        Assert.Equal(new("A", "Plugin A", "1.2.3.4", "Me", "Hi", 15, "https://example.test/a.zip", "stable", Repo), plugin);
    }

    [Theory]
    [InlineData("\"15\"", 15)]
    [InlineData("\"x\"", 0)]
    [InlineData("1.5", 0)]
    [InlineData("null", 0)]
    public void Reads_the_api_level_in_any_form(string level, int expected)
    {
        string json = $$"""[{ "InternalName": "A", "AssemblyVersion": "1", "DownloadLinkInstall": "u", "DalamudApiLevel": {{level}} }]""";

        Assert.Equal(expected, Assert.Single(PluginCatalog.Parse(json, Repo)).DalamudApiLevel);
    }

    [Fact]
    public void Skips_unusable_entries_and_sorts_the_others_by_name()
    {
        IReadOnlyList<RemotePlugin> plugins = PluginCatalog.Parse("""
            [ "text", {},
              { "AssemblyVersion": "1", "DownloadLinkInstall": "u" },
              { "InternalName": "NoVersion", "DownloadLinkInstall": "u" },
              { "InternalName": "NoLink", "AssemblyVersion": "1" },
              { "InternalName": "zeta", "AssemblyVersion": "1", "DownloadLinkInstall": "u" },
              { "InternalName": "X", "Name": "Beta", "AssemblyVersion": "1", "DownloadLinkInstall": "u" },
              { "InternalName": "Y", "Name": "alpha", "AssemblyVersion": "1", "DownloadLinkInstall": "u" } ]
            """, Repo);

        Assert.Equal(["alpha", "Beta", "zeta"], plugins.Select(p => p.Name));
    }

    [Fact]
    public async Task Downloads_the_list_and_the_plugin()
    {
        FakeServer server = new(request => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(request.RequestUri!.AbsoluteUri == Repo
                ? """[{ "InternalName": "A", "AssemblyVersion": "1", "DownloadLinkInstall": "https://example.test/a.zip" }]"""
                : request.RequestUri.AbsoluteUri),
        });
        PluginCatalog catalog = new(new HttpClient(server));

        RemotePlugin plugin = Assert.Single(await catalog.FetchAsync(Repo, TestContext.Current.CancellationToken));
        using MemoryStream file = await catalog.DownloadAsync(plugin, TestContext.Current.CancellationToken);

        Assert.Equal("https://example.test/a.zip", new StreamReader(file).ReadToEnd());
        Assert.Equal(["MultiXIVLauncher/3.0 application/json", "MultiXIVLauncher/3.0 application/zip"], server.Headers);
    }

    [Fact]
    public async Task Reports_a_repository_that_does_not_answer()
    {
        PluginCatalog catalog = new(new HttpClient(new FakeServer(_ => new HttpResponseMessage(HttpStatusCode.NotFound))));

        await Assert.ThrowsAsync<HttpRequestException>(() => catalog.FetchAsync(Repo, TestContext.Current.CancellationToken));
    }

    private sealed class FakeServer(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<string> Headers { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Headers.Add($"{request.Headers.UserAgent} {request.Headers.Accept}");
            return Task.FromResult(answer(request));
        }
    }
}
