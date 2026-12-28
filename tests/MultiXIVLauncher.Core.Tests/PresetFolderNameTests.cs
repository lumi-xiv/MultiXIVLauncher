using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Tests;

public class PresetFolderNameTests
{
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
