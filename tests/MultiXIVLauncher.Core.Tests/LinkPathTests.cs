using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>Links in folders with unusual names. Fixed after 3.0.2.</summary>
public sealed class LinkPathTests : IDisposable
{
    private readonly TempRoot _root = new();

    public void Dispose() => _root.Dispose();

    [Theory]
    [InlineData("a&b")]
    [InlineData("a & b")]
    [InlineData("100%")]
    [InlineData("%PATH%")]
    [InlineData("a^b!c!(d)")]
    [InlineData("é, è;=")]
    public void Links_work_in_a_folder_with_special_characters(string name)
    {
        string target = _root.Folder(name + @"\Shared");
        string link = _root.Junction(name + @"\Characters\addon", target);

        Assert.True(FsUtil.IsLinkTo(link, target));
        File.WriteAllText(Path.Combine(link, "seen.txt"), "seen");
        Assert.Equal("seen", File.ReadAllText(Path.Combine(target, "seen.txt")));
    }
}
