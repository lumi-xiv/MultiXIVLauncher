using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>Numbers of new characters and groups. Fixed after 3.0.2.</summary>
public sealed class NumberingTests : IDisposable
{
    private readonly TempRoot _root = new();

    public void Dispose() => _root.Dispose();

    [Fact]
    public void The_first_number_is_one()
    {
        Assert.Equal(1, DataLayout.NextFreeId(_root.At("Groups"), []));
    }

    [Fact]
    public void A_new_number_follows_those_in_use()
    {
        Assert.Equal(5, DataLayout.NextFreeId(_root.At("Groups"), [1, 4]));
    }

    [Fact]
    public void A_number_whose_folder_is_still_there_is_not_used_again()
    {
        _root.Write(@"Groups\7\dalamudConfig.json", "{}");
        _root.Folder(@"Groups\notes");

        Assert.Equal(8, DataLayout.NextFreeId(_root.At("Groups"), [1]));
    }
}
