using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>Two presets must never share a folder. Fixed after 3.0.2.</summary>
public sealed class PresetNameTests : IDisposable
{
    private readonly TempRoot _root = new();

    public void Dispose() => _root.Dispose();

    private bool Free(string name, string? own, params string[] others) =>
        _root.Layout.IsPresetNameFree(name, own == null ? null : _root.At(own), others.Select(_root.At));

    [Theory]
    [InlineData("My Bards")]
    [InlineData("My_Bards")]
    [InlineData("my bards")]
    [InlineData("My:Bards")]
    public void A_name_that_leads_to_the_folder_of_another_preset_is_taken(string name)
    {
        Assert.False(Free(name, null, @"Presets\My_Bards"));
        Assert.False(Free(name, @"Presets\Own", @"Presets\My_Bards"));
    }

    [Fact]
    public void A_folder_left_by_a_deleted_preset_is_taken_unless_it_is_empty()
    {
        _root.Write(@"Presets\Left\a.txt", "a");
        _root.Folder(@"Presets\Empty");

        Assert.False(Free("Left", null));
        Assert.True(Free("Empty", null));
        Assert.True(Free("New", null));
    }

    [Fact]
    public void A_preset_can_keep_its_name_and_change_its_case()
    {
        _root.Write(@"Presets\Bards\a.txt", "a");

        Assert.True(Free("Bards", @"Presets\Bards", @"Presets\Other"));
        Assert.True(Free("BARDS", @"Presets\Bards"));
        // Two presets of an older version that already share a folder: leaving the page must stay possible.
        Assert.True(Free("Bards", @"Presets\Bards", @"Presets\Bards"));
    }
}
