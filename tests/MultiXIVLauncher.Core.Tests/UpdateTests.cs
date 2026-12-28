using MultiXIVLauncher.Core.Update;

namespace MultiXIVLauncher.Core.Tests;

public sealed class UpdateTests : IDisposable
{
    private readonly TempRoot _root = new();
    private readonly string _app;

    public UpdateTests() => _app = _root.Folder("app");

    public void Dispose() => _root.Dispose();

    private sealed class Progress : IProgress<double>
    {
        public List<double> Values { get; } = [];

        public void Report(double value) => Values.Add(value);
    }

    [Theory]
    [InlineData("config.json", true)]
    [InlineData("CONFIG.JSON", true)]
    [InlineData("config.json.bak", true)]
    [InlineData("Characters/1/x.txt", true)]
    [InlineData(@"Shared\XIVLauncher\x.txt", true)]
    [InlineData("Presets", true)]
    [InlineData("Groups/1", true)]
    [InlineData("cache/x", true)]
    [InlineData("MultiXIVLauncher.log", true)]
    [InlineData(".update-staging-1/x", true)]
    [InlineData(".update-backup-1/x", true)]
    [InlineData("MultiXIVLauncher.exe", false)]
    [InlineData("fr/config.json", false)]
    [InlineData("CharactersOld/x", false)]
    public void Knows_which_files_belong_to_the_player(string path, bool isProtected)
    {
        Assert.Equal(isProtected, UpdateApplier.IsProtected(path));
    }

    [Fact]
    public void Installs_the_new_files_and_leaves_the_data_of_the_player()
    {
        _root.Write(@"app\launcher.exe", "old");
        _root.Write(@"app\config.json", "mine");
        _root.Write(@"app\unrelated.txt", "stays");
        string zip = _root.ZipFile("u.zip", ("launcher.exe", "new"), ("fr/texts.dll", "fr"), ("config.json", "default"), ("Characters/1/x.txt", "x"));
        Progress progress = new();

        Assert.Equal(2, UpdateApplier.Apply(zip, _app, progress));

        Assert.Equal("new", _root.Read(@"app\launcher.exe"));
        Assert.Equal("fr", _root.Read(@"app\fr\texts.dll"));
        Assert.Equal("mine", _root.Read(@"app\config.json"));
        Assert.Equal("stays", _root.Read(@"app\unrelated.txt"));
        Assert.Equal([_root.At(@"app\fr")], Directory.GetDirectories(_app));
        Assert.Equal(progress.Values.Order(), progress.Values);
        Assert.Equal(1.0, progress.Values[^1]);
    }

    [Fact]
    public void Refuses_an_archive_that_writes_outside_the_application()
    {
        _root.Write(@"app\launcher.exe", "old");
        string zip = _root.ZipFile("u.zip", ("launcher.exe", "new"), ("../../evil.txt", "x"));

        Assert.Throws<InvalidDataException>(() => UpdateApplier.Apply(zip, _app));

        Assert.Equal("old", _root.Read(@"app\launcher.exe"));
        Assert.False(File.Exists(_root.At("evil.txt")));
        Assert.Empty(Directory.GetDirectories(_app));
    }

    [Fact]
    public void Puts_everything_back_when_a_file_is_in_use()
    {
        _root.Write(@"app\a.dll", "old a");
        string locked = _root.Write(@"app\z.dll", "old z");
        string zip = _root.ZipFile("u.zip", ("a.dll", "new a"), ("added.dll", "added"), ("z.dll", "new z"));

        using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Throws<IOException>(() => UpdateApplier.Apply(zip, _app));
        }

        Assert.Equal("old a", _root.Read(@"app\a.dll"));
        Assert.Equal("old z", _root.Read(@"app\z.dll"));
        Assert.False(File.Exists(_root.At(@"app\added.dll")));
        Assert.Empty(Directory.GetDirectories(_app));
    }

    [Theory]
    [InlineData("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", true)]
    [InlineData(" BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD\n", true)]
    [InlineData("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ae", false)]
    [InlineData("", false)]
    public async Task Checks_the_hash_of_the_download(string hash, bool valid)
    {
        // SHA-256 of "abc", from FIPS 180-2.
        Assert.Equal(valid, await UpdateApplier.VerifySha256Async(_root.Write("u.zip", "abc"), hash));
    }

    [Fact]
    public void Cleans_up_after_an_interrupted_update()
    {
        _root.Write(@"app\.update-staging-1\x", "x");
        _root.Write(@"app\.update-backup-1\x", "x");
        _root.Write(@"app\Characters\x", "x");

        UpdateApplier.CleanupLeftovers(_app);
        UpdateApplier.CleanupLeftovers(_root.At("missing"));

        Assert.Equal([_root.At(@"app\Characters")], Directory.GetDirectories(_app));
    }

    [Fact]
    public void Removes_the_old_updater_only_once_the_new_one_is_there()
    {
        _root.Write(@"app\Updater.exe", "old");
        _root.Write(@"app\Updater.dll", "old");
        _root.Write(@"app\launcher.exe", "x");

        Assert.Equal(0, LegacyCleanup.Run(_app));
        Assert.True(File.Exists(_root.At(@"app\Updater.exe")));

        _root.Write(@"app\MultiXIVUpdater.exe", "new");
        Assert.Equal(2, LegacyCleanup.Run(_app));
        Assert.Equal(["MultiXIVUpdater.exe", "launcher.exe"], Directory.GetFiles(_app).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Reads_the_update_manifest()
    {
        UpdateManifest manifest = UpdateManifest.Parse("""{ "version": "3.0.3", "url": "u", "sha256": "h", "releaseNotes": "n" }""")!;

        Assert.Equal(("3.0.3", "u", "h", "n"), (manifest.Version, manifest.Url, manifest.Sha256, manifest.ReleaseNotes));
        Assert.Null(UpdateManifest.Parse("<html>"));
    }

    [Theory]
    [InlineData("3.0.2", "3.0.3", true)]
    [InlineData("3.0.9", "3.0.10", true)]
    [InlineData("3.0.2", "3.0.2", false)]
    [InlineData("3.0.2.0", "3.0.2", false)]
    [InlineData("3.0.2", "3.0.1", false)]
    [InlineData("3.0.2", "v3.0.3", false)]
    [InlineData("3.0.2", "", false)]
    public void Knows_a_newer_version(string local, string remote, bool newer)
    {
        Assert.Equal(newer, UpdateManifest.IsNewer(Version.Parse(local), remote));
    }
}
