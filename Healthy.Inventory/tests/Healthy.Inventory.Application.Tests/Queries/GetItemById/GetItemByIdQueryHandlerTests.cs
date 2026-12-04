using Healthy.Inventory.Application.Queries.GetItemById;
using Healthy.Inventory.Application.Tests.Helpers;
using Healthy.Inventory.Domain.Repositories;
using Healthy.Shared.Domain.Common;
using Moq;
using Shouldly;
using InventoryItemAggregate = Healthy.Inventory.Domain.Aggregates.InventoryItem;

namespace Healthy.Inventory.Application.Tests.Queries.GetItemById;

public class GetItemByIdQueryHandlerTests
{
    private readonly Mock<IInventoryItemRepository> _repositoryMock;
    private readonly GetItemByIdQueryHandler _handler;

    public GetItemByIdQueryHandlerTests()
    {
        _repositoryMock = new Mock<IInventoryItemRepository>();
        _handler = new GetItemByIdQueryHandler(_repositoryMock.Object);
    }

    [Fact]
    public async Task GivenValidId_WhenHandling_ThenReturnsItem()
    {
        var item = TestDataBuilder.CreateItem(itemCode: "MED-001", name: "Bandages");
        var query = new GetItemByIdQuery(item.Id);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(item.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(item));

        var result = await _handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Id.ShouldBe(item.Id);
        result.Value.Name.ShouldBe("Bandages");
    }

    [Fact]
    public async Task GivenNonExistentId_WhenHandling_ThenReturnsNotFound()
    {
        var id = Guid.NewGuid();
        _repositoryMock
            .Setup(r => r.GetByIdAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<InventoryItemAggregate>(Error.NotFound("InventoryItem", id)));

        var result = await _handler.HandleAsync(new GetItemByIdQuery(id), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }
}
