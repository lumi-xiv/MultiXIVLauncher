using System.Text.Json.Nodes;
using MultiXIVLauncher.Core.Overrides;
using MultiXIVLauncher.Core.Plugins;
using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>XIVLauncher stores the full path of the folder of the game updates. Fixed after 3.0.2.</summary>
public sealed class PatchFolderTests : IDisposable
{
    private const string Xiv = @"Characters\2\AppData\Roaming\XIVLauncher\";

    private readonly TempRoot _root = new();

    public void Dispose() => _root.Dispose();

    private string Launch(string patchPath, string xiv = Xiv)
    {
        JsonObject settings = new() { ["GamePath"] = @"D:\Games\FFXIV", ["AddonList"] = """[{"Path":"C:\\été\\a.exe"}]""", ["PatchPath"] = patchPath.Replace("{root}", _root.Dir) };
        _root.Write(xiv + "launcherConfigV3.json", settings.ToJsonString());
        List<string> errors = [];
        LaunchPreparer.Prepare(_root.Layout, new PluginStore(_root.Layout), new(2, null, false, false, []), null, errors.Add);
        Assert.Empty(errors);
        JsonNode after = JsonNode.Parse(_root.Read(xiv + "launcherConfigV3.json"))!;
        Assert.Equal((string)settings["GamePath"]!, (string)after["GamePath"]!);
        Assert.Equal((string)settings["AddonList"]!, (string)after["AddonList"]!);
        return (string)after["PatchPath"]!;
    }

    [Theory]
    [InlineData(@"C:\old launcher\Characters\2\AppData\Roaming\XIVLauncher\patches")]
    [InlineData(@"C:\old launcher\Characters\2\AppData\XIVLauncher\patches\")]
    [InlineData(@"{root}\Characters\1\AppData\Roaming\XIVLauncher\patches")] // copied by the presets of older versions
    public void The_folder_of_another_profile_is_replaced_by_the_one_of_the_character(string stored)
    {
        Assert.Equal(_root.At(Xiv + "patches"), Launch(stored));
    }

    [Fact]
    public void It_follows_the_old_folder_of_a_character()
    {
        const string flat = @"Characters\2\AppData\XIVLauncher\";

        Assert.Equal(_root.At(flat + "patches"), Launch(@"C:\old\Characters\2\AppData\Roaming\XIVLauncher\patches", flat));
    }

    [Theory]
    [InlineData(@"{root}\Characters\2\AppData\Roaming\XIVLauncher\patches")]
    [InlineData(@"E:\FFXIV patches")]
    [InlineData(@"E:\Characters\patches")]
    [InlineData(@"C:\Users\someone\AppData\Roaming\XIVLauncher\patches")]
    [InlineData("")]
    public void Its_own_folder_and_a_folder_chosen_by_the_player_are_kept(string stored)
    {
        Assert.Equal(stored.Replace("{root}", _root.Dir), Launch(stored));
    }

    [Fact]
    public void A_file_that_needs_nothing_is_not_written()
    {
        _root.Write(Xiv + "launcherConfigV3.json", """{"GamePath":"D:\\Games"}""");

        Assert.False(PatchFolder.Repair(_root.Layout, 2));
        Assert.False(PatchFolder.Repair(_root.Layout, 3));

        Assert.Equal("""{"GamePath":"D:\\Games"}""", _root.Read(Xiv + "launcherConfigV3.json"));
        Assert.Single(Directory.GetFiles(_root.At(Xiv)));
    }
}
