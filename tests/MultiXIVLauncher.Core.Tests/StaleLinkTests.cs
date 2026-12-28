using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>Links that no longer lead to the shared folders of this installation. Fixed after 3.0.2.</summary>
public sealed class StaleLinkTests : IDisposable
{
    private const string Addon = @"Characters\1\AppData\Roaming\XIVLauncher\addon";
    private const string Shared = @"Shared\XIVLauncher\";

    private readonly TempRoot _root = new();
    private readonly SharedStore _store;

    public StaleLinkTests() => _store = new SharedStore(_root.Layout, new JunctionLinker());

    public void Dispose() => _root.Dispose();

    [Fact]
    public void Remakes_a_link_to_a_missing_folder()
    {
        // Happens when the launcher folder is renamed: Dalamud then fails to download its files.
        _root.Junction(Addon, _root.Folder("old"));
        Directory.Delete(_root.At("old"));

        Assert.Equal([new("addon", LinkState.Repaired)], _store.EnsureLinks(["addon"], 1));

        _root.Write(Addon + @"\seen.txt", "seen");
        Assert.Equal("seen", _root.Read(Shared + @"addon\seen.txt"));
    }

    [Fact]
    public void Remakes_a_link_to_another_installation_and_keeps_its_files()
    {
        // Happens when the launcher folder is copied: both installations would share the same files.
        _root.Write(@"other\Shared\XIVLauncher\addon\keep.txt", "keep");
        _root.Junction(Addon, _root.At(@"other\Shared\XIVLauncher\addon"));

        Assert.Equal(LinkState.Repaired, _store.EnsureLinks(["addon"], 1)[0].State);

        Assert.Empty(Directory.GetFiles(_root.At(Addon)));
        Assert.Equal("keep", _root.Read(@"other\Shared\XIVLauncher\addon\keep.txt"));
    }

    [Fact]
    public void Keeps_a_good_link_written_in_another_case()
    {
        _root.Junction(Addon, _root.Folder(Shared + "addon").ToUpperInvariant() + @"\");

        Assert.Equal(LinkState.AlreadyLinked, _store.EnsureLinks(["addon"], 1)[0].State);
    }
}
