using Healthy.Inventory.Application.Commands.UpdateItem;
using Healthy.Inventory.Application.Tests.Helpers;
using Healthy.Inventory.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;
using Moq;
using Shouldly;
using InventoryItemAggregate = Healthy.Inventory.Domain.Aggregates.InventoryItem;

namespace Healthy.Inventory.Application.Tests.Commands.UpdateItem;

public class UpdateItemCommandHandlerTests
{
    private readonly Mock<IInventoryItemRepository> _repositoryMock;
    private readonly Mock<IDomainEventDispatcher> _eventDispatcherMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly UpdateItemCommandHandler _handler;

    public UpdateItemCommandHandlerTests()
    {
        _repositoryMock = new Mock<IInventoryItemRepository>();
        _eventDispatcherMock = new Mock<IDomainEventDispatcher>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _handler = new UpdateItemCommandHandler(_repositoryMock.Object, _eventDispatcherMock.Object, _unitOfWorkMock.Object);
    }

    [Fact]
    public async Task GivenValidCommand_WhenHandling_ThenItemIsUpdatedAndReturned()
    {
        var item = TestDataBuilder.CreateItem(itemCode: "MED-001", name: "Bandages");
        var command = new UpdateItemCommand(
            item.Id,
            "Bandages Premium",
            "Sterile bandages",
            "Supplies",
            150,
            "pieces",
            15);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(item.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(item));

        _repositoryMock
            .Setup(r => r.UpdateAsync(It.IsAny<InventoryItemAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        _eventDispatcherMock
            .Setup(e => e.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Id.ShouldBe(item.Id);
        result.Value.Name.ShouldBe("Bandages Premium");
        result.Value.Quantity.ShouldBe(150);
        result.Value.MinimumQuantity.ShouldBe(15);
        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<InventoryItemAggregate>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenNonExistentItem_WhenHandling_ThenReturnsNotFound()
    {
        var itemId = Guid.NewGuid();
        var command = new UpdateItemCommand(itemId, "Name", null, "Supplies", 100, "pieces", 10);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(itemId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<InventoryItemAggregate>(Error.NotFound("InventoryItem", itemId)));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }
}
