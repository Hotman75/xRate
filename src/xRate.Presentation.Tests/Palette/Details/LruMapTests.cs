using xRate.Presentation.Palette.Details;

namespace xRate.Presentation.Tests.Palette.Details;

public class LruMapTests
{
    [Fact]
    public void Set_BeyondCapacity_EvictsTheLeastRecentlyUsed_NotEverything()
    {
        var map = new LruMap<string, int>(2);
        map.Set("a", 1);
        map.Set("b", 2);
        map.Set("c", 3);

        Assert.Equal(2, map.Count);
        Assert.False(map.TryGetValue("a", out _));
        Assert.True(map.TryGetValue("b", out int b));
        Assert.Equal(2, b);
        Assert.True(map.TryGetValue("c", out _));
    }

    [Fact]
    public void TryGetValue_MarksTheEntryAsRecentlyUsed()
    {
        var map = new LruMap<string, int>(2);
        map.Set("a", 1);
        map.Set("b", 2);
        Assert.True(map.TryGetValue("a", out _));

        map.Set("c", 3);

        Assert.True(map.TryGetValue("a", out _));
        Assert.False(map.TryGetValue("b", out _));
    }

    [Fact]
    public void TryPeek_DoesNotChangeTheOrder()
    {
        var map = new LruMap<string, int>(2);
        map.Set("a", 1);
        map.Set("b", 2);
        Assert.True(map.TryPeek("a", out int a));
        Assert.Equal(1, a);

        map.Set("c", 3);

        Assert.False(map.TryPeek("a", out _));
        Assert.True(map.TryPeek("b", out _));
    }

    [Fact]
    public void Set_ExistingKey_ReplacesTheValue_AndPromotesIt()
    {
        var map = new LruMap<string, int>(2);
        map.Set("a", 1);
        map.Set("b", 2);
        map.Set("a", 10);

        map.Set("c", 3);

        Assert.Equal(2, map.Count);
        Assert.True(map.TryGetValue("a", out int a));
        Assert.Equal(10, a);
        Assert.False(map.TryGetValue("b", out _));
    }

    [Fact]
    public void RemoveAndClear()
    {
        var map = new LruMap<string, int>(3);
        map.Set("a", 1);
        map.Set("b", 2);

        Assert.True(map.Remove("a"));
        Assert.False(map.Remove("a"));
        Assert.Equal(1, map.Count);

        map.Clear();
        Assert.Equal(0, map.Count);
        map.Set("c", 3);
        Assert.True(map.TryGetValue("c", out _));
    }

    [Fact]
    public void Capacity_BelowOne_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LruMap<string, int>(0));
    }
}
