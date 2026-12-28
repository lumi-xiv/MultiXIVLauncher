using System.Net;
using System.Security.Cryptography;
using System.Text;
using MultiXIVLauncher.Core.Update;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>What GitHub says about the latest version, its download, and the command line of the updater. Added after 3.0.2.</summary>
public sealed class UpdateReleaseTests : IDisposable
{
    private const string Hash = "9f512d9da2909900bceb8b30a12acc2feeb3b5c35c93c9327cf839a364b60aec";
    private const string Address = "https://github.com/lumi-xiv/MultiXIVLauncher/releases/download/v4.0.1/MultiXIVLauncher.zip";

    private readonly TempRoot _root = new();

    public void Dispose() => _root.Dispose();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static string Asset(string name = "MultiXIVLauncher.zip", string digest = $"\"sha256:{Hash}\"", string url = Address) =>
        $$"""{ "name": "{{name}}", "size": 941872, "digest": {{digest}}, "browser_download_url": "{{url}}" }""";

    private static string Answer(string assets, string tag = "\"v4.0.1\"") =>
        $$"""{ "tag_name": {{tag}}, "name": "MultiXIVLauncher 4.0.1", "draft": false, "assets": [ {{assets}} ] }""";

    private static void Refused(string json)
    {
        Assert.Null(LauncherRelease.Parse(json, out string? problem));
        Assert.False(string.IsNullOrWhiteSpace(problem));
    }

    [Fact]
    public void Reads_the_answer_of_GitHub()
    {
        LauncherRelease release = LauncherRelease.Parse(Answer(Asset()), out string? problem)!;

        Assert.Null(problem);
        Assert.Equal(new Version(4, 0, 1), release.Version);
        Assert.Equal(Address, release.Zip.ToString());
        Assert.Equal(Hash, release.Sha256);
        Assert.Equal("https://github.com/lumi-xiv/MultiXIVLauncher/releases/tag/v4.0.1", release.Page.ToString());
    }

    [Fact]
    public void Finds_the_zip_among_other_files()
    {
        string other = Asset("notes.txt", "null", "https://github.com/lumi-xiv/MultiXIVLauncher/releases/download/v4.0.1/notes.txt");

        Assert.Equal(Address, LauncherRelease.Parse(Answer(other + "," + Asset()), out _)!.Zip.ToString());
        Refused(Answer(other));
        Refused(Answer(""));
    }

    [Theory]
    [InlineData("\"4.0.1\"")]
    [InlineData("\"v4.0\"")]
    [InlineData("\"v4.0.1-beta\"")]
    [InlineData("\"v4.0.1\\n\"")]
    [InlineData("\"v4.0.99999999999\"")]
    [InlineData("null")]
    [InlineData("4")]
    public void Refuses_a_tag_that_is_not_a_version(string tag) => Refused(Answer(Asset(), tag));

    [Theory]
    [InlineData("null")]
    [InlineData("\"\"")]
    [InlineData("\"md5:9f512d9da2909900bceb8b30a12acc2f\"")]
    [InlineData("\"sha256:9f512d9d\"")]
    [InlineData("\"sha256:zf512d9da2909900bceb8b30a12acc2feeb3b5c35c93c9327cf839a364b60aec\"")]
    public void Refuses_a_download_that_cannot_be_checked(string digest) => Refused(Answer(Asset(digest: digest)));

    [Theory]
    [InlineData("http://github.com/lumi-xiv/MultiXIVLauncher/releases/download/v4.0.1/MultiXIVLauncher.zip")]
    [InlineData("https://github.com/someone/MultiXIVLauncher/releases/download/v4.0.1/MultiXIVLauncher.zip")]
    [InlineData("https://github.com.evil.test/lumi-xiv/MultiXIVLauncher/releases/download/v4.0.1/MultiXIVLauncher.zip")]
    [InlineData("https://github.com/lumi-xiv/MultiXIVLauncher/releases/download/v4.0.0/MultiXIVLauncher.zip")]
    [InlineData("")]
    public void Refuses_an_address_that_is_not_ours(string url) => Refused(Answer(Asset(url: url)));

    [Theory]
    [InlineData("<html>Sign in to the hotel</html>")]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{ "tag_name": "v4.0.1", "assets": null }""")]
    [InlineData("""{ "tag_name": "v4.0.1", "assets": [ null, 3 ] }""")]
    public void Refuses_anything_else(string json) => Refused(json);

    [Theory]
    [InlineData("4.0.0", true)]
    [InlineData("4.0.0.0", true)]
    [InlineData("3.9", true)]
    [InlineData("4.0.1", false)]
    [InlineData("4.0.1.0", false)]
    [InlineData("4.0.10", false)]
    [InlineData("4.1.0.0", false)]
    public void Knows_a_newer_version(string installed, bool newer)
    {
        Assert.Equal(newer, LauncherRelease.Parse(Answer(Asset()), out _)!.IsNewerThan(Version.Parse(installed)));
    }

    // ---------- Download ----------

    private sealed class FakeServer(Func<HttpContent?> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            HttpContent? content = answer();
            return Task.FromResult(content == null ? new HttpResponseMessage(HttpStatusCode.NotFound) : new(HttpStatusCode.OK) { Content = content });
        }
    }

    /// <summary>Gives its bytes, then either ends or stays silent. Its length is not known in advance.</summary>
    private sealed class SlowStream(byte[] bytes, bool silentAtTheEnd) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            int read = await base.ReadAsync(buffer, cancellationToken);
            if (read == 0 && silentAtTheEnd)
                await Task.Delay(Timeout.Infinite, cancellationToken);
            return read;
        }
    }

    private Task Download(Func<HttpContent?> answer, string content = "abc", TimeSpan? silence = null, long maxSize = 1000, CancellationToken? ct = null)
    {
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
        LauncherRelease release = new(new Version(4, 1, 0), new Uri(Address), hash, new Uri(Address));
        return UpdateDownload.SaveAsync(new HttpClient(new FakeServer(answer)), release, _root.At("update.zip"), ct ?? Token, silence, maxSize);
    }

    private void NothingLeft() => Assert.Empty(Directory.GetFiles(_root.Dir));

    [Fact]
    public async Task Saves_the_download()
    {
        _root.Write("update.zip", "left by an older download, and longer");

        await Download(() => new StringContent("abc"));

        Assert.Equal("abc", _root.Read("update.zip"));
    }

    [Fact]
    public async Task Refuses_a_download_with_another_hash()
    {
        UpdateException error = await Assert.ThrowsAsync<UpdateException>(() => Download(() => new StringContent("abd")));

        Assert.Equal(UpdateProblem.BadPackage, error.Problem);
        NothingLeft();
    }

    [Fact]
    public async Task Says_when_the_version_was_withdrawn()
    {
        await Assert.ThrowsAsync<HttpRequestException>(() => Download(() => null));
        NothingLeft();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Stops_a_download_that_is_too_big(bool sizeIsAnnounced)
    {
        string big = new('x', 1001);
        HttpContent content = sizeIsAnnounced ? new StringContent(big) : new StreamContent(new SlowStream(Encoding.UTF8.GetBytes(big), false));

        await Assert.ThrowsAsync<InvalidDataException>(() => Download(() => content, big));
        NothingLeft();
    }

    [Fact]
    public async Task Stops_a_download_that_stays_silent()
    {
        await Assert.ThrowsAsync<TimeoutException>(() =>
            Download(() => new StreamContent(new SlowStream("abc"u8.ToArray(), true)), silence: TimeSpan.FromMilliseconds(200)));
        NothingLeft();
    }

    [Fact]
    public async Task A_download_can_be_cancelled()
    {
        using CancellationTokenSource cancel = new(200);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Download(() => new StreamContent(new SlowStream("abc"u8.ToArray(), true)), ct: cancel.Token));
        NothingLeft();
    }

    // ---------- Command line of the updater ----------

    [Theory]
    [InlineData("fr")]
    [InlineData(null)]
    public void The_updater_reads_what_the_launcher_writes(string? language)
    {
        UpdaterCommand install = new(UpdaterMode.Install, 42, Hash, new Version(4, 1, 0), language);
        UpdaterCommand repair = new(UpdaterMode.Repair, 42, "", null, language);

        Assert.Equal(install, UpdaterCommand.Parse(install.ToArguments()));
        Assert.Equal(repair, UpdaterCommand.Parse(repair.ToArguments()));
        Assert.Equal(["--repair", "42", .. language == null ? Array.Empty<string>() : ["--lang=fr"]], repair.ToArguments());
    }

    [Theory]
    [InlineData]
    [InlineData("--lang=fr")]
    [InlineData("--install")]
    [InlineData("--install", "x", Hash, "4.1.0")]
    [InlineData("--install", "42", Hash)]
    [InlineData("--install", "42", "", "4.1.0")]
    [InlineData("--install", "42", Hash, "new")]
    [InlineData("--repair")]
    [InlineData("--repair", "x")]
    [InlineData("42", "C:\\app", "C:\\u.zip", "C:\\app\\MultiXIVLauncher.exe", Hash)] // how 3.0.2 starts it
    public void Anything_else_asks_for_nothing(params string[] args)
    {
        Assert.Equal(UpdaterMode.None, UpdaterCommand.Parse(args).Mode);
    }
}
