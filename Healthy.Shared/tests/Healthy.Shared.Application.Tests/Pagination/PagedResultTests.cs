using Healthy.Shared.Application.Pagination;
using Shouldly;

namespace Healthy.Shared.Application.Tests.Pagination;

/// <summary>Calculs de pagination des réponses de liste.</summary>
public sealed class PagedResultTests
{
    [Theory]
    [InlineData(1, 10, 25, 3, false, true)]
    [InlineData(2, 10, 25, 3, true, true)]
    [InlineData(3, 10, 25, 3, true, false)]
    [InlineData(1, 10, 20, 2, false, true)]
    [InlineData(1, 10, 0, 0, false, false)]
    [InlineData(1, 0, 25, 0, false, false)]
    public void Given_APage_When_Creating_Then_TotalPagesAndNeighboursAreDeduced(int page, int pageSize, int total, int pages, bool previous, bool next)
    {
        var result = PagedResult<int>.Create([1, 2], page, pageSize, total);

        result.Items.ShouldBe([1, 2]);
        result.Page.ShouldBe(page);
        result.PageSize.ShouldBe(pageSize);
        result.TotalCount.ShouldBe(total);
        result.TotalPages.ShouldBe(pages);
        result.HasPreviousPage.ShouldBe(previous);
        result.HasNextPage.ShouldBe(next);
    }
}
