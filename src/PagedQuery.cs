using System;

namespace Siphonophore.Stolon;

/// <summary>
/// The paging and search parameters a list endpoint receives from the shared paginated table.
/// </summary>
/// <remarks>The package carries <see cref="Search"/> and <see cref="Filter"/> but never applies them. The endpoint does.</remarks>
public sealed class PagedQuery
{
    /// <summary>Gets or sets the number of items to skip.</summary>
    public int Skip { get; set; }

    /// <summary>Gets or sets the number of items to take. A value of zero or less means fifty when the query is paged by <see cref="PagedResultExtensions.ToPagedResult{T}"/>.</summary>
    public int Take { get; set; } = 50;

    /// <summary>Gets or sets the search term, or <c>null</c> for none.</summary>
    public string? Search { get; set; }

    /// <summary>Gets or sets the filter value, or <c>null</c> for none.</summary>
    public string? Filter { get; set; }

    /// <summary>
    /// Gives the same query with its paging held to what an endpoint allows.
    /// </summary>
    /// <param name="maxTake">The most items one page may hold. 200 by default.</param>
    /// <returns>A copy whose skip is not negative and whose take is from 1 to <paramref name="maxTake"/>, with 50 for a take of zero or less.</returns>
    public PagedQuery Clamp(int maxTake = 200)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxTake, 1);
        return new PagedQuery
        {
            Skip = Math.Max(0, Skip),
            Take = Math.Min(Take <= 0 ? 50 : Take, maxTake),
            Search = Search,
            Filter = Filter
        };
    }
}
