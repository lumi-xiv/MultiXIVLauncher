using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Tests;

public sealed class FsUtilTests : IDisposable
{
    private readonly TempRoot _root = new();

    public void Dispose() => _root.Dispose();

    [Fact]
    public void Delete_removes_a_link_but_not_what_it_points_to()
    {
        _root.Write(@"shared\plugin.dll", "dll");
        _root.Write(@"victim\sub\file.txt", "x");
        _root.Junction(@"victim\sub\link", _root.At("shared"));

        FsUtil.DeleteDirectorySafe(_root.At("victim"));

        Assert.False(Directory.Exists(_root.At("victim")));
        Assert.Equal("dll", _root.Read(@"shared\plugin.dll"));
    }

    [Fact]
    public void Delete_removes_only_the_link_when_given_a_link()
    {
        _root.Write(@"shared\plugin.dll", "dll");
        string link = _root.Junction("link", _root.At("shared"));

        FsUtil.DeleteDirectorySafe(link);

        Assert.False(Directory.Exists(link));
        Assert.Equal("dll", _root.Read(@"shared\plugin.dll"));
    }

    [Fact]
    public void Delete_removes_read_only_files()
    {
        File.SetAttributes(_root.Write(@"victim\file.txt", "x"), FileAttributes.ReadOnly);

        FsUtil.DeleteDirectorySafe(_root.At("victim"));

        Assert.False(Directory.Exists(_root.At("victim")));
    }

    [Fact]
    public void Delete_accepts_a_missing_folder()
    {
        FsUtil.DeleteDirectorySafe(_root.At("missing"));
    }

    [Fact]
    public void Size_counts_the_whole_tree_without_the_links()
    {
        _root.Write(@"shared\big.bin", "0123456789");
        _root.Write(@"dir\a.txt", "123");
        _root.Write(@"dir\sub\b.txt", "45");
        _root.Junction(@"dir\link", _root.At("shared"));

        Assert.Equal(5, FsUtil.SizeOf(_root.At("dir")));
        Assert.Equal(0, FsUtil.SizeOf(_root.At(@"dir\link")));
        Assert.Equal(0, FsUtil.SizeOf(_root.At("missing")));
    }

    [Fact]
    public void Copy_replaces_files_and_keeps_the_others()
    {
        _root.Write(@"src\a.txt", "new");
        _root.Write(@"src\sub\b.txt", "b");
        _root.Write(@"dst\a.txt", "older");
        _root.Write(@"dst\mine.txt", "mine");

        FsUtil.CopyDirectory(_root.At("src"), _root.At("dst"), true, []);

        Assert.Equal("new", _root.Read(@"dst\a.txt"));
        Assert.Equal("b", _root.Read(@"dst\sub\b.txt"));
        Assert.Equal("mine", _root.Read(@"dst\mine.txt"));
    }

    [Fact]
    public void Copy_without_overwrite_stops_on_a_different_file()
    {
        _root.Write(@"src\a.txt", "new");
        _root.Write(@"dst\a.txt", "older");

        Assert.Throws<IOException>(() => FsUtil.CopyDirectory(_root.At("src"), _root.At("dst"), false, []));
        Assert.Equal("older", _root.Read(@"dst\a.txt"));
    }

    [Fact]
    public void Copy_skips_a_file_of_the_same_size_and_date()
    {
        DateTime date = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(_root.Write(@"src\a.txt", "new"), date);
        File.SetLastWriteTimeUtc(_root.Write(@"dst\a.txt", "old"), date);

        FsUtil.CopyDirectory(_root.At("src"), _root.At("dst"), true, []);

        Assert.Equal("old", _root.Read(@"dst\a.txt"));
    }

    [Fact]
    public void Copy_does_not_follow_a_link_of_the_source()
    {
        _root.Write(@"shared\plugin.dll", "dll");
        _root.Junction(@"src\installedPlugins", _root.At("shared"));

        FsUtil.CopyDirectory(_root.At("src"), _root.At("dst"), true, []);

        Assert.False(Directory.Exists(_root.At(@"dst\installedPlugins")));
    }

    [Fact]
    public void Copy_does_not_write_through_a_link_of_the_destination()
    {
        _root.Write(@"shared\plugin.dll", "shared");
        _root.Write(@"src\installedPlugins\plugin.dll", "preset");
        _root.Junction(@"dst\installedPlugins", _root.At("shared"));

        FsUtil.CopyDirectory(_root.At("src"), _root.At("dst"), true, []);

        Assert.Equal("shared", _root.Read(@"shared\plugin.dll"));
    }

    [Fact]
    public void Copy_leaves_out_shared_folders_only_right_under_XIVLauncher()
    {
        _root.Write(@"src\XIVLauncher\ADDON\a.txt", "a");
        _root.Write(@"src\XIVLauncher\pluginConfigs\addon\b.txt", "b");

        FsUtil.CopyDirectory(_root.At("src"), _root.At("dst"), true, ["addon"]);

        Assert.False(Directory.Exists(_root.At(@"dst\XIVLauncher\addon")));
        Assert.Equal("b", _root.Read(@"dst\XIVLauncher\pluginConfigs\addon\b.txt"));
    }

    [Fact]
    public void Merge_moves_what_is_missing_and_drops_the_duplicates()
    {
        _root.Write(@"src\both.txt", "12345");
        _root.Write(@"src\sub\both.txt", "123");
        _root.Write(@"src\sub\new.txt", "new");
        _root.Write(@"src\newdir\c.txt", "c");
        _root.Write(@"dst\both.txt", "kept");
        _root.Write(@"dst\sub\both.txt", "kept too");

        long dropped = FsUtil.MergeInto(_root.At("src"), _root.At("dst"));

        Assert.Equal(8, dropped);
        Assert.Equal("kept", _root.Read(@"dst\both.txt"));
        Assert.Equal("kept too", _root.Read(@"dst\sub\both.txt"));
        Assert.Equal("new", _root.Read(@"dst\sub\new.txt"));
        Assert.Equal("c", _root.Read(@"dst\newdir\c.txt"));
        Assert.False(Directory.Exists(_root.At("src")));
    }

    [Fact]
    public void Merge_drops_a_link_without_touching_its_target()
    {
        _root.Write(@"other\plugin.dll", "dll");
        _root.Junction(@"src\link", _root.At("other"));

        FsUtil.MergeInto(_root.At("src"), _root.At("dst"));

        Assert.False(Directory.Exists(_root.At("src")));
        Assert.False(Directory.Exists(_root.At(@"dst\link")));
        Assert.Equal("dll", _root.Read(@"other\plugin.dll"));
    }

    [Theory]
    [InlineData("Bards", "Bards")]
    [InlineData("My Bards", "My_Bards")]
    [InlineData("a/b:c?", "a_b_c_")]
    [InlineData("  ", "Preset")]
    [InlineData(null, "Preset")]
    public void Preset_folder_name_is_a_valid_folder_name(string? preset, string folder)
    {
        Assert.Equal(folder, FsUtil.PresetFolderName(preset));
    }
}
