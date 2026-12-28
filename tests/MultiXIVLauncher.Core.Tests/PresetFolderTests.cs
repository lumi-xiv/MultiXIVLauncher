using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>Merging, renaming and finding the folders of presets. Fixed after 3.0.2.</summary>
public sealed class PresetFolderTests : IDisposable
{
    private const string Plugins = @"AppData\Roaming\XIVLauncher\installedPlugins\";
    private const string Configs = @"AppData\Roaming\XIVLauncher\pluginConfigs\";
    private const string Shared = @"Shared\XIVLauncher\";
    private static readonly string[] Folders = ["addon", "installedPlugins"];

    private readonly TempRoot _root = new();
    private readonly SharedStore _store;

    public PresetFolderTests() => _store = new SharedStore(_root.Layout, new JunctionLinker());

    public void Dispose() => _root.Dispose();

    [Fact]
    public void Merging_a_preset_keeps_the_plugins_found_only_there()
    {
        _root.Write(@"Presets\P\" + Plugins + @"Only\1.0.0.0\Only.dll", "only");
        _root.Write(@"Presets\P\" + Plugins + @"Both\1.0.0.0\Both.dll", "1234");
        _root.Write(Shared + @"installedPlugins\Both\1.0.0.0\Both.dll", "shared");
        _root.Write(@"Presets\P\AppData\XIVLauncher\addon\b.txt", "old layout");
        _root.Write(@"Presets\P\" + Configs + "c.json", "{}");
        _root.Write(@"Presets\Q\" + Plugins + @"Other\1.0.0.0\Other.dll", "other preset");

        long freed = _store.MergePreset(Folders, _root.At(@"Presets\P"));

        Assert.Equal(4, freed);
        Assert.Equal("only", _root.Read(Shared + @"installedPlugins\Only\1.0.0.0\Only.dll"));
        Assert.Equal("shared", _root.Read(Shared + @"installedPlugins\Both\1.0.0.0\Both.dll"));
        Assert.Equal("old layout", _root.Read(Shared + @"addon\b.txt"));
        Assert.False(Directory.Exists(_root.At(@"Presets\P\" + Plugins)));
        Assert.False(Directory.Exists(_root.At(@"Presets\P\AppData\XIVLauncher\addon")));
        Assert.Equal("{}", _root.Read(@"Presets\P\" + Configs + "c.json"));
        Assert.True(File.Exists(_root.At(@"Presets\Q\" + Plugins + @"Other\1.0.0.0\Other.dll")));
    }

    [Fact]
    public void Merging_a_preset_that_does_not_exist_does_nothing()
    {
        Assert.Equal(0, _store.MergePreset(Folders, _root.At(@"Presets\None")));
        Assert.False(Directory.Exists(_root.At("Presets")));
    }

    [Fact]
    public void A_preset_needs_a_migration_only_when_it_holds_shared_files()
    {
        Assert.False(_store.PresetNeedsMigration(Folders, _root.At(@"Presets\P")));
        _root.Write(@"Presets\P\" + Configs + "c.json", "{}");
        _root.Folder(@"Presets\P\" + Plugins);
        Assert.False(_store.PresetNeedsMigration(Folders, _root.At(@"Presets\P")));

        _root.Write(@"Presets\P\" + Plugins + "a.txt", "a");

        Assert.True(_store.PresetNeedsMigration(Folders, _root.At(@"Presets\P")));
    }

    [Fact]
    public void Renaming_moves_the_folder()
    {
        _root.Write(@"Presets\Old\a.txt", "a");

        _store.MovePreset(Folders, _root.At(@"Presets\Old"), _root.At(@"Presets\New"));

        Assert.Equal("a", _root.Read(@"Presets\New\a.txt"));
        Assert.False(Directory.Exists(_root.At(@"Presets\Old")));
    }

    [Theory]
    [InlineData("")]
    [InlineData(@"Presets\Gone")]
    public void Renaming_a_preset_without_a_folder_creates_one(string old)
    {
        _store.MovePreset(Folders, old.Length == 0 ? old : _root.At(old), _root.At(@"Presets\New"));

        Assert.True(Directory.Exists(_root.At(@"Presets\New")));
    }

    [Fact]
    public void Renaming_to_a_folder_that_holds_files_is_refused_and_changes_neither()
    {
        _root.Write(@"Presets\Old\a.txt", "old");
        _root.Write(@"Presets\New\a.txt", "new");

        Assert.Throws<IOException>(() => _store.MovePreset(Folders, _root.At(@"Presets\Old"), _root.At(@"Presets\New")));

        Assert.Equal("old", _root.Read(@"Presets\Old\a.txt"));
        Assert.Equal("new", _root.Read(@"Presets\New\a.txt"));
    }

    [Fact]
    public void Renaming_to_an_empty_folder_takes_its_place()
    {
        _root.Write(@"Presets\Old\a.txt", "a");
        _root.Folder(@"Presets\New");

        _store.MovePreset(Folders, _root.At(@"Presets\Old"), _root.At(@"Presets\New"));

        Assert.Equal("a", _root.Read(@"Presets\New\a.txt"));
        Assert.False(Directory.Exists(_root.At(@"Presets\Old")));
    }

    [Fact]
    public void Renaming_one_of_two_presets_that_share_a_folder_leaves_the_files_of_the_other()
    {
        _root.Write(@"Presets\Both\a.txt", "a");

        _store.MovePreset(Folders, _root.At(@"Presets\Both"), _root.At(@"Presets\New"), usedByAnother: true);

        Assert.Equal("a", _root.Read(@"Presets\New\a.txt"));
        Assert.Equal("a", _root.Read(@"Presets\Both\a.txt"));
    }

    [Fact]
    public void Renaming_to_the_same_folder_keeps_its_files()
    {
        _root.Write(@"Presets\P\a.txt", "a");

        _store.MovePreset(Folders, _root.At(@"Presets\P"), _root.At(@"presets\p"));

        Assert.Equal("a", _root.Read(@"Presets\P\a.txt"));
    }

    [Fact]
    public void Keeps_the_folder_of_a_preset_of_this_installation()
    {
        Assert.Equal(_root.At(@"Presets\Other_Name"), _root.Layout.PresetDir(_root.At(@"Presets\Other_Name"), "Bards"));
    }

    [Theory]
    [InlineData(@"C:\old launcher\Presets\Bards")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData(@"Presets\Bards")]
    [InlineData(@"{root}\Presets")]
    [InlineData(@"{root}\Presets\")]
    [InlineData(@"{root}\Presets\..")]
    [InlineData(@"{root}\Presets\..\Characters")]
    [InlineData(@"{root}\Presets\a\b")]
    [InlineData(@"{root}\Characters")]
    public void Finds_the_folder_again_from_the_name_when_the_stored_path_is_elsewhere(string? stored)
    {
        Assert.Equal(_root.At(@"Presets\My_Bards"), _root.Layout.PresetDir(stored?.Replace("{root}", _root.Dir), "My Bards"));
    }

    [Theory]
    [InlineData("..", "Preset")]
    [InlineData(".", "Preset")]
    [InlineData("Bards.", "Bards")]
    public void A_preset_name_never_leads_out_of_the_presets_folder(string name, string folder)
    {
        // Deleting a preset deletes its folder: ".." would be the whole launcher.
        Assert.Equal(folder, FsUtil.PresetFolderName(name));
    }
}
