using System.Net;
using System.Text.Json.Nodes;
using MultiXIVLauncher.Core.Plugins;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>What a hostile or hijacked plugin repository could try. Fixed after 3.0.2.</summary>
public sealed class PluginPathTests : IDisposable
{
    private const string Plugins = @"Shared\XIVLauncher\installedPlugins\";

    private readonly TempRoot _root = new();
    private readonly PluginStore _store;

    public PluginPathTests() => _store = new PluginStore(_root.Layout);

    public void Dispose() => _root.Dispose();

    private static RemotePlugin Remote(string name, string version = "1.0.0.0", string url = "https://example.test/a.zip") =>
        new(name, name, version, null, null, 15, url, null, "https://example.test/repo.json");

    private static MemoryStream Zip(string name, string? version) =>
        TempRoot.Zip((name + ".json", new JsonObject { ["InternalName"] = name, ["AssemblyVersion"] = version }.ToJsonString()));

    private void AssertNothingInstalled()
    {
        Assert.Empty(_store.ListInstalled());
        Assert.Equal("x", _root.Read(@"Characters\1\precious.txt"));
        Assert.Equal("x", _root.Read(@"Shared\XIVLauncher\addon\precious.txt"));
        Assert.Empty(Directory.GetDirectories(_root.At("Shared"), ".tmp-*"));
    }

    private void WritePreciousFiles()
    {
        _root.Write(@"Characters\1\precious.txt", "x");
        _root.Write(@"Shared\XIVLauncher\addon\precious.txt", "x");
    }

    [Theory]
    [InlineData(@"..\..\..\..\Characters")]
    [InlineData("../../../../Characters")]
    [InlineData(@"C:\Characters")]
    [InlineData("..")]
    [InlineData(".")]
    [InlineData("")]
    [InlineData("latest")]
    public void Refuses_a_version_that_is_not_a_version(string version)
    {
        WritePreciousFiles();

        Assert.Throws<IOException>(() => _store.InstallFromZip(Zip("A", version), Remote("A")));

        AssertNothingInstalled();
    }

    [Fact]
    public void Checks_the_version_of_the_repository_too()
    {
        WritePreciousFiles();

        Assert.Throws<IOException>(() => _store.InstallFromZip(Zip("A", null), Remote("A", @"..\..\..\..\Characters")));

        AssertNothingInstalled();
    }

    [Theory]
    [InlineData("..")]
    [InlineData(".")]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("A.")]
    [InlineData("A ")]
    [InlineData("a/b")]
    [InlineData(@"..\addon")]
    [InlineData("C:x")]
    public void Refuses_a_plugin_whose_name_is_not_a_folder_name(string name)
    {
        WritePreciousFiles();

        Assert.Throws<IOException>(() => _store.InstallFromZip(TempRoot.Zip(("x.json", "{}")), Remote(name)));

        AssertNothingInstalled();
    }

    [Theory]
    [InlineData("")]
    [InlineData(".")]
    [InlineData(" ")]
    [InlineData("C:x")]
    [InlineData(@"A\1.0.0.0")]
    public void Uninstall_ignores_a_name_that_is_not_a_folder_name(string name)
    {
        _store.InstallFromZip(Zip("A", "1.0.0.0"), Remote("A"));

        _store.Uninstall(name);

        Assert.Single(_store.ListInstalled());
        Assert.True(Directory.Exists(_root.At(Plugins + @"A\1.0.0.0")));
    }

    [Theory]
    [InlineData("https://example.test/repo.json", true)]
    [InlineData("HTTPS://example.test/repo.json", true)]
    [InlineData("http://example.test/repo.json", false)]
    [InlineData("file:///C:/repo.json", false)]
    [InlineData("example.test/repo.json", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_https_addresses_are_secure(string? url, bool secure)
    {
        Assert.Equal(secure, PluginCatalog.IsSecureUrl(url));
    }

    [Fact]
    public async Task Never_reads_a_list_or_a_plugin_over_plain_http()
    {
        CountingServer server = new();
        PluginCatalog catalog = new(new HttpClient(server));
        CancellationToken ct = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<IOException>(() => catalog.FetchAsync("http://example.test/repo.json", ct));
        await Assert.ThrowsAsync<IOException>(() => catalog.DownloadAsync(Remote("A", url: "http://example.test/a.zip"), ct));

        Assert.Equal(0, server.Requests);
    }

    private sealed class CountingServer : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[]") });
        }
    }
}
