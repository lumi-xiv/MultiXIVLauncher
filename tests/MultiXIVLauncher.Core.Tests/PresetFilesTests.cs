using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>What a preset takes from a character and gives to another one. Fixed after 3.0.2.</summary>
public sealed class PresetFilesTests : IDisposable
{
    private const string Roaming = @"AppData\Roaming\XIVLauncher\";
    private const string Flat = @"AppData\XIVLauncher\";
    private const string Game = @"Documents\My Games\FINAL FANTASY XIV - A Realm Reborn\";
    private const string BossMod = @"AppData\Roaming\vbm\";

    private readonly TempRoot _root = new();

    public void Dispose() => _root.Dispose();

    /// <summary>A character that was launched once: settings, account, logs and caches together.</summary>
    private void Fill(string owner, string xiv)
    {
        _root.Write(owner + xiv + "dalamudConfig.json", "dalamud");
        _root.Write(owner + xiv + "dalamudUI.ini", "windows");
        _root.Write(owner + xiv + @"pluginConfigs\BardToolbox.json", "plugin");
        _root.Write(owner + xiv + @"pluginConfigs\BossMod\a.json", "in a folder");
        _root.Write(owner + BossMod + @"autorot\a.json", "rotation");
        _root.Write(owner + Game + "FFXIV.cfg", "game");
        _root.Write(owner + Game + @"FFXIV_CHR1\HOTBAR.DAT", "hotbar");

        _root.Write(owner + xiv + "accountsList.json", "account");
        _root.Write(owner + xiv + "launcherConfigV3.json", "account");
        _root.Write(owner + xiv + "uidCache.json", "session");
        _root.Write(owner + xiv + "output.log", "log");
        _root.Write(owner + xiv + "dalamudConfig.json.mxl.bak", "old");
        _root.Write(owner + xiv + @"installedPlugins\A\1.0.0.0\A.dll", "plugin");
        _root.Write(owner + @"AppData\Roaming\Microsoft\x.txt", "windows");
        _root.Write(owner + @"AppData\Local\NVIDIA\cache.bin", "cache");
        _root.Write(owner + Game + @"screenshots\a.png", "picture");
        _root.Write(owner + Game + @"FFXIV_CHR1\log\00000000.log", "chat");
    }

    private string[] Files(string relative)
    {
        string dir = _root.At(relative);
        return Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(dir, f)).Order(StringComparer.Ordinal).ToArray();
    }

    private static string[] Settings(string xiv) => new[]
    {
        xiv + "dalamudConfig.json", xiv + "dalamudUI.ini", xiv + @"pluginConfigs\BardToolbox.json", xiv + @"pluginConfigs\BossMod\a.json",
        BossMod + @"autorot\a.json", Game + "FFXIV.cfg", Game + @"FFXIV_CHR1\HOTBAR.DAT"
    }.Order(StringComparer.Ordinal).ToArray();

    [Theory]
    [InlineData(Roaming)]
    [InlineData(Flat)]
    public void A_preset_takes_the_settings_of_a_character_and_nothing_else(string xiv)
    {
        Fill(@"Characters\1\", xiv);

        PresetFiles.FromCharacter(_root.Layout, 1, _root.At(@"Presets\P"));

        Assert.Equal(Settings(Roaming), Files(@"Presets\P"));
    }

    [Theory]
    [InlineData(Roaming)]
    [InlineData(Flat)]
    public void A_preset_gives_its_settings_and_never_an_account(string xiv)
    {
        // As older versions made it: a copy of the whole character.
        Fill(@"Presets\P\", xiv);
        _root.Write(@"Characters\2\" + Roaming + "accountsList.json", "mine");

        PresetFiles.ToCharacter(_root.Layout, _root.At(@"Presets\P"), 2);

        Assert.Equal(Settings(Roaming).Append(Roaming + "accountsList.json").Order(StringComparer.Ordinal), Files(@"Characters\2"));
        Assert.Equal("mine", _root.Read(@"Characters\2\" + Roaming + "accountsList.json"));
    }

    [Fact]
    public void A_character_that_uses_the_old_folder_receives_the_settings_there()
    {
        _root.Write(@"Characters\2\" + Flat + "launcherConfigV3.json", "{}");
        _root.Write(@"Presets\P\" + Roaming + "dalamudConfig.json", "preset");

        PresetFiles.ToCharacter(_root.Layout, _root.At(@"Presets\P"), 2);

        Assert.Equal("preset", _root.Read(@"Characters\2\" + Flat + "dalamudConfig.json"));
        Assert.False(Directory.Exists(_root.At(@"Characters\2\" + Roaming)));
    }

    [Fact]
    public void A_downloaded_preset_brings_only_settings()
    {
        Fill(@"temp\P\", Roaming);

        PresetFiles.Import(_root.At(@"temp\P"), _root.At(@"Presets\P"));

        Assert.Equal(Settings(Roaming), Files(@"Presets\P"));
    }

    [Fact]
    public void Settings_missing_from_the_preset_stay_as_they_are()
    {
        _root.Write(@"Presets\P\" + Roaming + "dalamudConfig.json", "preset");
        _root.Write(@"Characters\2\" + Game + "FFXIV.cfg", "own");

        PresetFiles.ToCharacter(_root.Layout, _root.At(@"Presets\P"), 2);

        Assert.Equal("own", _root.Read(@"Characters\2\" + Game + "FFXIV.cfg"));
        Assert.Equal("preset", _root.Read(@"Characters\2\" + Roaming + "dalamudConfig.json"));
    }

    [Fact]
    public void Read_only_settings_are_replaced_too()
    {
        _root.Write(@"Presets\P\" + Game + "FFXIV.cfg", "preset, longer");
        File.SetAttributes(_root.Write(@"Characters\2\" + Game + "FFXIV.cfg", "own"), FileAttributes.ReadOnly);

        PresetFiles.ToCharacter(_root.Layout, _root.At(@"Presets\P"), 2);

        Assert.Equal("preset, longer", _root.Read(@"Characters\2\" + Game + "FFXIV.cfg"));
    }
}
