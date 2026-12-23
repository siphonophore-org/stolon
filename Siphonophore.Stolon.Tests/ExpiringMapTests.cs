using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Siphonophore.Stolon.Tests;

/// <summary>Verifies that <see cref="ExpiringMap{TKey, TValue}"/> forgets on time and stays within its capacity.</summary>
public class ExpiringMapTests
{
    private readonly FakeTimeProvider _time = new();

    private ExpiringMap<string, int> Map(int capacity = 3) => new(capacity, TimeSpan.FromMinutes(1), _time);

    /// <summary>
    /// An entry is gone once its lifetime is over, and setting it again starts a new one.
    /// True: a remembered answer is never older than the map allows.
    /// False: stale entries would be served.
    /// </summary>
    [Fact]
    public void TryGet_AfterTheLifetime_IsFalse()
    {
        var map = Map();
        map.Set("a", 1);
        _time.Advance(TimeSpan.FromSeconds(40));
        map.Set("a", 2);
        map.Set("b", 3, TimeSpan.FromSeconds(5));
        _time.Advance(TimeSpan.FromSeconds(40));

        Assert.True(map.TryGet("a", out var value));
        Assert.Equal(2, value);
        Assert.False(map.Contains("b"));
        Assert.Equal("a", Assert.Single(map.Snapshot()).Key);
        _time.Advance(TimeSpan.FromSeconds(20));
        Assert.False(map.TryGet("a", out _));
        Assert.Equal(0, map.Count);
    }

    /// <summary>
    /// A full map drops the entry set longest ago.
    /// True: memory has a limit and the newest entries stay.
    /// False: the map would grow, or forget everything at once.
    /// </summary>
    [Fact]
    public void Set_WhenFull_DropsTheOldest()
    {
        var map = Map();
        map.Set("a", 1);
        map.Set("b", 2);
        map.Set("c", 3);
        map.Set("a", 4);
        map.Set("d", 5);

        Assert.Equal(["c", "a", "d"], map.Snapshot().Select(e => e.Key));
        Assert.Equal(3, map.Count);
    }

    /// <summary>
    /// Adding marks a key once, and removing frees it.
    /// True: a value seen before is recognized.
    /// False: a repeat would pass as new.
    /// </summary>
    [Fact]
    public void TryAdd_TakesAKeyOnce()
    {
        var map = Map();

        Assert.True(map.TryAdd("a", 1));
        Assert.False(map.TryAdd("a", 2));
        Assert.True(map.Remove("a"));
        Assert.False(map.Remove("a"));
        Assert.True(map.TryAdd("a", 3));
        _time.Advance(TimeSpan.FromMinutes(1));
        Assert.True(map.TryAdd("a", 4));
    }

    /// <summary>
    /// Entries can be removed by a test, and all at once.
    /// True: only the matching entries go.
    /// False: a clean up would miss some or take too many.
    /// </summary>
    [Fact]
    public void RemoveWhere_RemovesOnlyMatches()
    {
        var map = Map();
        map.Set("a", 1);
        map.Set("b", 2);
        map.Set("c", 3);

        Assert.Equal(2, map.RemoveWhere((_, v) => v != 2));
        Assert.Equal("b", Assert.Single(map.Snapshot()).Key);
        map.Clear();
        Assert.Empty(map.Snapshot());
    }

    /// <summary>
    /// Many threads change, read, and copy one map at once.
    /// True: no change is lost and no copy throws.
    /// False: sorting or counting a live map would fail under load.
    /// </summary>
    [Fact]
    public void Update_FromManyThreads_LosesNothing()
    {
        var map = new ExpiringMap<int, int>(100, TimeSpan.FromMinutes(1));

        Parallel.For(0, 20_000, i =>
        {
            map.Update(i % 50, (_, count) => count + 1);
            if (i % 100 == 0)
            {
                Assert.InRange(map.Snapshot().OrderBy(e => e.Value).Count(), 1, 50);
            }
        });

        Assert.Equal(20_000, map.Snapshot().Sum(e => e.Value));
    }
}
