using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Tests;

public sealed class DataLayoutTests : IDisposable
{
    private const string Roaming = @"Characters\7\AppData\Roaming\XIVLauncher";
    private const string Flat = @"Characters\7\AppData\XIVLauncher";

    private readonly TempRoot _root = new();

    public void Dispose() => _root.Dispose();

    [Fact]
    public void Finds_the_files_of_an_existing_installation()
    {
        DataLayout layout = _root.Layout;

        Assert.Equal(_root.At(@"Shared\XIVLauncher"), layout.SharedXivDir);
        Assert.Equal(_root.At(@"Characters\7\Documents\My Games\FINAL FANTASY XIV - A Realm Reborn"), layout.CharacterGameConfigDir(7));
        Assert.Equal(_root.At(Roaming + @"\dalamudConfig.json"), layout.CharacterDalamudConfigPath(7));
        Assert.Equal(_root.At(@"Groups\2\GameConfig"), layout.GroupGameConfigDir(2));
        Assert.Equal(_root.At(@"Groups\2\dalamudConfig.json"), layout.GroupDalamudConfigPath(2));
    }

    [Fact]
    public void Uses_the_old_flat_folder_while_it_holds_the_data()
    {
        _root.Write(Flat + @"\launcherConfigV3.json", "{}");

        Assert.Equal(_root.At(Flat), _root.Layout.CharacterXivDir(7));
    }

    [Fact]
    public void Prefers_the_roaming_folder_when_both_exist()
    {
        _root.Write(Flat + @"\launcherConfigV3.json", "{}");
        _root.Folder(Roaming);

        Assert.Equal(_root.At(Roaming), _root.Layout.CharacterXivDir(7));
    }

    [Fact]
    public void Ignores_a_flat_folder_that_only_holds_links()
    {
        _root.Junction(Flat + @"\addon", _root.Folder("target"));

        Assert.Equal(_root.At(Roaming), _root.Layout.CharacterXivDir(7));
    }
}
