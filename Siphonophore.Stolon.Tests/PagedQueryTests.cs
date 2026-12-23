using Xunit;

namespace Siphonophore.Stolon.Tests;

/// <summary>Verifies that <see cref="PagedQuery"/> starts at the first page of fifty with no search or filter.</summary>
public class PagedQueryTests
{
    /// <summary>
    /// A new query skips nothing, takes fifty, and has no search or filter.
    /// True: an endpoint that receives no parameters returns the first fifty items.
    /// False: a default query would be empty or unbounded.
    /// </summary>
    [Fact]
    public void NewQuery_HasTheDefaults()
    {
        var query = new PagedQuery();

        Assert.Equal(0, query.Skip);
        Assert.Equal(50, query.Take);
        Assert.Null(query.Search);
        Assert.Null(query.Filter);
    }

    /// <summary>
    /// A clamped query keeps its search and holds its paging to the bounds.
    /// True: an endpoint needs one call to be safe.
    /// False: a caller could ask for a negative start or a page of any size.
    /// </summary>
    [Fact]
    public void Clamp_HoldsPagingToTheBounds()
    {
        var clamped = new PagedQuery { Skip = -5, Take = 5000, Search = "a", Filter = "b" }.Clamp();

        Assert.Equal((0, 200, "a", "b"), (clamped.Skip, clamped.Take, clamped.Search, clamped.Filter));
        Assert.Equal(50, new PagedQuery { Take = 0 }.Clamp().Take);
        Assert.Equal(10, new PagedQuery { Take = 0 }.Clamp(10).Take);
        Assert.Throws<System.ArgumentOutOfRangeException>(() => new PagedQuery().Clamp(0));
    }
}
