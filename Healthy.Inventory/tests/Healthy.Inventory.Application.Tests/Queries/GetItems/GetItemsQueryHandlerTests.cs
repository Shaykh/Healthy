using Healthy.Inventory.Application.Queries.GetItems;
using Healthy.Inventory.Application.Tests.Helpers;
using Healthy.Shared.Domain.Common;
using Healthy.Inventory.Domain.Repositories;
using Moq;
using Shouldly;
using InventoryItemAggregate = Healthy.Inventory.Domain.Aggregates.InventoryItem;

namespace Healthy.Inventory.Application.Tests.Queries.GetItems;

public class GetItemsQueryHandlerTests
{
    private readonly Mock<IInventoryItemRepository> _repositoryMock;
    private readonly GetItemsQueryHandler _handler;

    public GetItemsQueryHandlerTests()
    {
        _repositoryMock = new Mock<IInventoryItemRepository>();
        _handler = new GetItemsQueryHandler(_repositoryMock.Object);
    }

    [Fact]
    public async Task GivenValidQuery_WhenHandling_ThenReturnsPaginatedList()
    {
        var item1 = TestDataBuilder.CreateItem(itemCode: "MED-001", name: "Bandages");
        var item2 = TestDataBuilder.CreateItem(itemCode: "MED-002", name: "Gloves");
        var items = new List<InventoryItemAggregate> { item1, item2 };
        var query = new GetItemsQuery(Search: null, Category: null, Page: 1, PageSize: 20);

        _repositoryMock
            .Setup(r => r.GetAsync(null, null, 1, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<InventoryItemAggregate>>(items));

        _repositoryMock
            .Setup(r => r.GetTotalCountAsync(null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(2));

        var result = await _handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Items.Count.ShouldBe(2);
        result.Value.Page.ShouldBe(1);
        result.Value.PageSize.ShouldBe(20);
        result.Value.TotalCount.ShouldBe(2);
    }

    [Fact]
    public async Task GivenSearchAndCategory_WhenHandling_ThenCallsRepositoryWithParams()
    {
        var items = new List<InventoryItemAggregate>();
        var query = new GetItemsQuery(Search: "band", Category: "Supplies", Page: 2, PageSize: 10);

        _repositoryMock
            .Setup(r => r.GetAsync("band", "Supplies", 2, 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<InventoryItemAggregate>>(items));

        _repositoryMock
            .Setup(r => r.GetTotalCountAsync("band", "Supplies", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(0));

        var result = await _handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.TotalCount.ShouldBe(0);
        _repositoryMock.Verify(r => r.GetAsync("band", "Supplies", 2, 10, It.IsAny<CancellationToken>()), Times.Once);
    }
}
