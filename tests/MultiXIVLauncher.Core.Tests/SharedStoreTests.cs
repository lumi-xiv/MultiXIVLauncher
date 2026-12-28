using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Tests;

public sealed class SharedStoreTests : IDisposable
{
    private const string Xiv = @"Characters\1\AppData\Roaming\XIVLauncher\";
    private const string Flat = @"Characters\1\AppData\XIVLauncher\";
    private const string Shared = @"Shared\XIVLauncher\";
    private static readonly string[] Folders = ["addon", "installedPlugins"];

    private readonly TempRoot _root = new();
    private readonly SharedStore _store;

    public SharedStoreTests() => _store = new SharedStore(_root.Layout, new JunctionLinker());

    public void Dispose() => _root.Dispose();

    [Fact]
    public void Links_a_new_character_to_the_shared_folders()
    {
        IReadOnlyList<LinkResult> results = _store.EnsureLinks(Folders, 1);

        Assert.Equal([new("addon", LinkState.Linked), new("installedPlugins", LinkState.Linked)], results);
        _root.Write(Xiv + @"addon\seen.txt", "seen");
        Assert.Equal("seen", _root.Read(Shared + @"addon\seen.txt"));
        Assert.True(Directory.Exists(_root.At(@"Characters\1\Documents")));
    }

    [Fact]
    public void Leaves_existing_links_alone()
    {
        _store.EnsureLinks(Folders, 1);

        Assert.All(_store.EnsureLinks(Folders, 1), r => Assert.Equal(LinkState.AlreadyLinked, r.State));
    }

    [Fact]
    public void Replaces_an_empty_folder_with_a_link()
    {
        _root.Folder(Xiv + "addon");

        Assert.Equal(LinkState.Linked, _store.EnsureLinks(["addon"], 1)[0].State);
        Assert.True(FsUtil.IsLink(_root.At(Xiv + "addon")));
    }

    [Fact]
    public void Never_replaces_a_folder_that_holds_files()
    {
        _root.Write(Xiv + @"addon\mine.txt", "mine");

        Assert.Equal(LinkState.NeedsMigration, _store.EnsureLinks(["addon"], 1)[0].State);
        Assert.Equal("mine", _root.Read(Xiv + @"addon\mine.txt"));
        Assert.False(FsUtil.IsLink(_root.At(Xiv + "addon")));
    }

    [Fact, Trait("Known defect", "stale links")]
    public void Takes_a_link_to_a_missing_folder_for_a_good_one()
    {
        // Happens when the launcher folder is renamed: Dalamud then fails to download its files.
        _root.Junction(Xiv + "addon", _root.Folder("old"));
        Directory.Delete(_root.At("old"));

        Assert.Equal(LinkState.AlreadyLinked, _store.EnsureLinks(["addon"], 1)[0].State);
        Assert.Throws<DirectoryNotFoundException>(() => Directory.GetFiles(_root.At(Xiv + "addon")));
    }

    [Fact]
    public void Removes_the_links_left_in_the_old_flat_folder()
    {
        _root.Write(@"old\keep.txt", "keep");
        _root.Junction(Flat + "addon", _root.At("old"));

        _store.EnsureLinks(Folders, 1);

        Assert.False(Directory.Exists(_root.At(Flat)));
        Assert.Equal("keep", _root.Read(@"old\keep.txt"));
    }

    [Fact]
    public void Links_inside_the_flat_folder_while_it_holds_the_data()
    {
        _root.Write(Flat + "launcherConfigV3.json", "{}");

        _store.EnsureLinks(["addon"], 1);

        Assert.True(FsUtil.IsLink(_root.At(Flat + "addon")));
        Assert.False(Directory.Exists(_root.At(Xiv)));
    }

    [Fact]
    public void Asks_for_a_migration_only_when_real_files_are_there()
    {
        Assert.False(_store.NeedsMigration(Folders, 1));
        _store.EnsureLinks(["addon"], 1);
        _root.Write(Shared + @"addon\a.txt", "a");
        _root.Folder(Xiv + "installedPlugins");
        Assert.False(_store.NeedsMigration(Folders, 1));

        _root.Write(Xiv + @"installedPlugins\a.txt", "a");
        Assert.True(_store.NeedsMigration(Folders, 1));
    }

    [Fact]
    public void Migration_moves_the_files_to_the_shared_folder_and_links_it()
    {
        _root.Write(Shared + @"addon\both.txt", "shared");
        _root.Write(Xiv + @"addon\both.txt", "1234");
        _root.Write(Xiv + @"addon\new.txt", "new");

        long freed = _store.Migrate(Folders, 1);

        Assert.Equal(4, freed);
        Assert.Equal("shared", _root.Read(Shared + @"addon\both.txt"));
        Assert.Equal("new", _root.Read(Shared + @"addon\new.txt"));
        Assert.True(FsUtil.IsLink(_root.At(Xiv + "addon")));
        Assert.True(FsUtil.IsLink(_root.At(Xiv + "installedPlugins")));
    }

    [Fact]
    public void Pruning_a_preset_removes_its_copies_of_the_shared_folders()
    {
        _root.Write(@"Presets\P\AppData\Roaming\XIVLauncher\addon\a.txt", "123");
        _root.Write(@"Presets\P\AppData\XIVLauncher\addon\b.txt", "45");
        _root.Write(@"Presets\P\AppData\Roaming\XIVLauncher\pluginConfigs\c.json", "{}");
        _root.Write(@"Presets\Q\AppData\Roaming\XIVLauncher\addon\d.txt", "d");

        long freed = _store.PrunePreset(Folders, _root.At(@"Presets\P"));

        Assert.Equal(5, freed);
        Assert.False(Directory.Exists(_root.At(@"Presets\P\AppData\Roaming\XIVLauncher\addon")));
        Assert.False(Directory.Exists(_root.At(@"Presets\P\AppData\XIVLauncher\addon")));
        Assert.Equal("{}", _root.Read(@"Presets\P\AppData\Roaming\XIVLauncher\pluginConfigs\c.json"));
        Assert.Equal("d", _root.Read(@"Presets\Q\AppData\Roaming\XIVLauncher\addon\d.txt"));
    }

    [Fact]
    public void Shared_size_counts_everything_under_Shared()
    {
        Assert.Equal(0, _store.SharedSize());

        _root.Write(Shared + @"addon\a.txt", "123");
        _root.Write(@"Shared\b.txt", "45");

        Assert.Equal(5, _store.SharedSize());
    }
}
