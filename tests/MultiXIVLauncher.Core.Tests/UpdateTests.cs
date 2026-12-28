using MultiXIVLauncher.Core.Update;

namespace MultiXIVLauncher.Core.Tests;

public sealed class UpdateTests : IDisposable
{
    private readonly TempRoot _root = new();
    private readonly string _app;

    public UpdateTests() => _app = _root.Folder("app");

    public void Dispose() => _root.Dispose();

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
}
