using MultiXIVLauncher.Core.Dalamud;
using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>
/// XIVLauncher only removes old versions when it downloads a new one and no game is open,
/// which seldom happens with several clients: they pile up in the shared folder.
/// </summary>
public sealed class OldDalamudTests : IDisposable
{
    private const string Hooks = @"Shared\XIVLauncher\addon\Hooks\";
    private const string Assets = @"Shared\XIVLauncher\dalamudAssets\";

    private readonly TempRoot _root = new();

    public void Dispose() => _root.Dispose();

    /// <summary>Two old versions, the one used last, and what must never go.</summary>
    private void Installation()
    {
        Dalamud("15.0.4.2", new(2026, 12, 1));
        Dalamud("15.0.5.0-47-gc55be22c6", new(2026, 12, 10));
        Dalamud("15.0.6.0", new(2026, 12, 19));
        _root.Write(Hooks + @"dev\Dalamud.dll", "copy for developers");
        foreach (string version in new[] { "449", "452", "454", "dev", "local" })
            _root.Write(Assets + version + @"\UIRes\logo.png", "12345");
        _root.Write(Assets + "asset.ver", "454");
    }

    private void Dalamud(string version, DateTime date)
    {
        _root.Dalamud(version, "15.0.0.0", "release", date);
        Directory.SetCreationTimeUtc(_root.At(Hooks + version), date);
    }

    private string[] Left(string folder) =>
        Directory.EnumerateDirectories(_root.At(folder)).Select(d => Path.GetFileName(d)!).Order(StringComparer.Ordinal).ToArray();

    [Fact]
    public void Old_versions_go_and_the_one_in_use_stays()
    {
        Installation();

        OldDalamud.Cleanup result = OldDalamud.Remove(_root.Layout);

        Assert.Equal(["15.0.6.0", "dev"], Left(Hooks));
        Assert.Equal(["454", "dev", "local"], Left(Assets));
        Assert.Equal(["15.0.4.2", "15.0.5.0-47-gc55be22c6", "449", "452"], result.Removed.Order(StringComparer.Ordinal));
        Assert.True(result.Freed > 10);
    }

    [Fact]
    public void A_second_run_finds_nothing()
    {
        Installation();
        OldDalamud.Remove(_root.Layout);

        OldDalamud.Cleanup result = OldDalamud.Remove(_root.Layout);

        Assert.Empty(result.Removed);
        Assert.Equal(0, result.Freed);
    }

    [Fact]
    public void A_version_being_downloaded_stays()
    {
        Installation();
        _root.Write(Hooks + @"15.0.7.0\Dalamud.dll", "not finished: no version.json yet");
        _root.Write(Assets + @"455\UIRes\logo.png", "not finished: asset.ver still says 454");

        OldDalamud.Remove(_root.Layout);

        Assert.Contains("15.0.7.0", Left(Hooks));
        Assert.Contains("455", Left(Assets));
    }

    [Fact]
    public void Going_back_to_an_older_version_does_not_remove_the_newer_one()
    {
        Dalamud("15.0.6.0", new(2026, 12, 1));
        Dalamud("15.0.6.0-85-g2585433d0", new(2026, 12, 10));
        File.SetLastWriteTimeUtc(_root.At(Hooks + @"15.0.6.0\version.json"), new(2026, 12, 20));

        Assert.Empty(OldDalamud.Remove(_root.Layout).Removed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a number")]
    [InlineData("460")]
    public void Assets_stay_when_the_version_in_use_is_not_certain(string? version)
    {
        Installation();
        File.Delete(_root.At(Assets + "asset.ver"));
        if (version != null)
            _root.Write(Assets + "asset.ver", version);

        OldDalamud.Remove(_root.Layout);

        Assert.Equal(["449", "452", "454", "dev", "local"], Left(Assets));
    }

    [Fact]
    public void Dalamud_stays_when_the_version_in_use_is_not_known()
    {
        _root.Write(Hooks + @"15.0.4.2\Dalamud.dll", "");
        _root.Write(Hooks + @"15.0.6.0\Dalamud.dll", "");

        Assert.Empty(OldDalamud.Remove(_root.Layout).Removed);
    }

    [Fact]
    public void Folders_that_are_not_a_version_stay()
    {
        Installation();
        foreach (string folder in new[] { Hooks + "my backup", Hooks + "15", Assets + "my backup", Assets + "-5" })
        {
            _root.Write(folder + @"\file.txt", "mine");
            Directory.SetCreationTimeUtc(_root.At(folder), new(2020, 1, 1));
        }

        OldDalamud.Remove(_root.Layout);

        Assert.True(File.Exists(_root.At(Hooks + @"my backup\file.txt")) && File.Exists(_root.At(Hooks + @"15\file.txt")));
        Assert.True(File.Exists(_root.At(Assets + @"my backup\file.txt")) && File.Exists(_root.At(Assets + @"-5\file.txt")));
    }

    [Fact]
    public void Links_are_left_alone_with_the_files_behind_them()
    {
        Installation();
        string elsewhere = Path.GetDirectoryName(_root.Write(@"elsewhere\keep.txt", "mine"))!;
        _root.Junction(Assets + "440", elsewhere);
        _root.Junction(Assets + @"449\inside", elsewhere);

        OldDalamud.Remove(_root.Layout);

        Assert.Contains("440", Left(Assets));
        Assert.DoesNotContain("449", Left(Assets));
        Assert.Equal("mine", _root.Read(@"elsewhere\keep.txt"));
    }

    [Fact]
    public void A_version_with_an_open_file_stays_whole()
    {
        Installation();
        using (File.OpenRead(_root.At(Hooks + @"15.0.4.2\Dalamud.dll")))
        {
            Assert.DoesNotContain("15.0.4.2", OldDalamud.Remove(_root.Layout).Removed);
            Assert.True(File.Exists(_root.At(Hooks + @"15.0.4.2\version.json")));
        }

        Assert.Equal(["15.0.4.2"], OldDalamud.Remove(_root.Layout).Removed);
    }

    [Fact]
    public void What_an_interrupted_cleanup_left_is_removed()
    {
        Installation();
        _root.Write(Hooks + @"14.0.5.1.old\half.dll", "");
        _root.Write(Assets + @"405.old\half.png", "");

        OldDalamud.Remove(_root.Layout);

        Assert.Equal(["15.0.6.0", "dev"], Left(Hooks));
        Assert.Equal(["454", "dev", "local"], Left(Assets));
    }

    [Fact]
    public void Nothing_happens_before_the_first_launch() => Assert.Empty(OldDalamud.Remove(_root.Layout).Removed);

    [Fact]
    public void A_game_of_this_launcher_uses_the_shared_files()
    {
        string boot = _root.At(@"Characters\1\AppData\Roaming\XIVLauncher\addon\Hooks\15.0.4.2\Dalamud.Boot.dll");

        Assert.True(OldDalamud.MayBeUsedBy(_root.Layout, [@"C:\Game\ffxiv_dx11.exe", boot]));
        Assert.True(OldDalamud.MayBeUsedBy(_root.Layout, [boot.ToUpperInvariant()]));
        Assert.True(OldDalamud.MayBeUsedBy(_root.Layout, [_root.At(Hooks + @"15.0.4.2\Dalamud.Boot.dll")]));
    }

    [Fact]
    public void A_game_of_another_launcher_does_not()
    {
        Assert.False(OldDalamud.MayBeUsedBy(_root.Layout,
            [@"C:\Game\ffxiv_dx11.exe", @"C:\Users\me\AppData\Roaming\XIVLauncher\addon\Hooks\15.0.6.0\Dalamud.Boot.dll"]));
        Assert.False(OldDalamud.MayBeUsedBy(_root.Layout, [_root.Dir + @" 2\Characters\1\addon\Hooks\15.0.6.0\Dalamud.Boot.dll"]));
    }

    [Fact]
    public void A_game_whose_Dalamud_is_not_found_may_use_them() =>
        Assert.True(OldDalamud.MayBeUsedBy(_root.Layout, [@"C:\Game\ffxiv_dx11.exe"]));
}
