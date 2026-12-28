using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Tests;

public sealed class LodestoneCacheTests : IDisposable
{
    private readonly TempRoot _root = new();
    private readonly LodestoneCache _cache;

    public LodestoneCacheTests() => _cache = new LodestoneCache(_root.At("cache"));

    public void Dispose() => _root.Dispose();

    private void Update(int character, int lodestoneId)
    {
        _root.Write($@"cache\{character}\portrait.jpg", "jpg");
        _cache.MarkUpdated(character, lodestoneId);
    }

    [Fact]
    public void A_character_just_updated_is_fresh()
    {
        Assert.False(_cache.IsFresh(1, 123));
        Update(1, 123);

        Assert.True(_cache.IsFresh(1, 123));
        Assert.False(_cache.IsFresh(2, 123));
    }

    [Fact]
    public void Another_Lodestone_id_is_downloaded_at_once()
    {
        Update(1, 123);

        Assert.False(_cache.IsFresh(1, 456));
    }

    [Fact]
    public void An_old_portrait_is_not_fresh()
    {
        Update(1, 123);
        File.SetLastWriteTimeUtc(_cache.PortraitPath(1), DateTime.UtcNow.AddMinutes(-16));

        Assert.False(_cache.IsFresh(1, 123));
    }

    [Fact]
    public void A_portrait_left_by_an_older_version_is_not_fresh()
    {
        _root.Write(@"cache\1\portrait.jpg", "jpg");

        Assert.False(_cache.IsFresh(1, 123));
    }
}
