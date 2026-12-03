using Healthy.Inventory.Application.Commands.DeleteItem;
using Healthy.Inventory.Application.Tests.Helpers;
using Healthy.Inventory.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Moq;
using Shouldly;
using InventoryItemAggregate = Healthy.Inventory.Domain.Aggregates.InventoryItem;

namespace Healthy.Inventory.Application.Tests.Commands.DeleteItem;

public class DeleteItemCommandHandlerTests
{
    private readonly Mock<IInventoryItemRepository> _repositoryMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly DeleteItemCommandHandler _handler;

    public DeleteItemCommandHandlerTests()
    {
        _repositoryMock = new Mock<IInventoryItemRepository>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _handler = new DeleteItemCommandHandler(_repositoryMock.Object, _unitOfWorkMock.Object);
    }

    [Fact]
    public async Task GivenExistingItem_WhenHandling_ThenItemIsDeleted()
    {
        var item = TestDataBuilder.CreateItem();
        var command = new DeleteItemCommand(item.Id);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(item.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(item));

        _repositoryMock
            .Setup(r => r.DeleteAsync(It.IsAny<InventoryItemAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _repositoryMock.Verify(r => r.DeleteAsync(item, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenNonExistentItem_WhenHandling_ThenReturnsNotFound()
    {
        var itemId = Guid.NewGuid();
        var command = new DeleteItemCommand(itemId);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(itemId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<InventoryItemAggregate>(Error.NotFound("InventoryItem", itemId)));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }
}
