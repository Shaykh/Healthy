using Healthy.Inventory.Application.Commands.AdjustItemQuantity;
using Healthy.Inventory.Application.Tests.Helpers;
using Healthy.Inventory.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Moq;
using Shouldly;
using InventoryItemAggregate = Healthy.Inventory.Domain.Aggregates.InventoryItem;

namespace Healthy.Inventory.Application.Tests.Commands.AdjustItemQuantity;

public class AdjustItemQuantityCommandHandlerTests
{
    private readonly Mock<IInventoryItemRepository> _repositoryMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly AdjustItemQuantityCommandHandler _handler;

    public AdjustItemQuantityCommandHandlerTests()
    {
        _repositoryMock = new Mock<IInventoryItemRepository>();
        _handler = new AdjustItemQuantityCommandHandler(_repositoryMock.Object, _unitOfWorkMock.Object);
    }

    [Fact]
    public async Task GivenValidPositiveDelta_WhenHandling_ThenQuantityIncreasedAndReturned()
    {
        var item = TestDataBuilder.CreateItem(quantity: 100);
        var command = new AdjustItemQuantityCommand(item.Id, 50);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(item.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(item));

        _repositoryMock
            .Setup(r => r.UpdateAsync(It.IsAny<InventoryItemAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Quantity.ShouldBe(150);
    }

    [Fact]
    public async Task GivenNonExistentItem_WhenHandling_ThenReturnsNotFound()
    {
        var itemId = Guid.NewGuid();
        var command = new AdjustItemQuantityCommand(itemId, 10);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(itemId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<InventoryItemAggregate>(Error.NotFound("InventoryItem", itemId)));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }

    [Fact]
    public async Task GivenNegativeDeltaExceedingQuantity_WhenHandling_ThenReturnsValidationError()
    {
        var item = TestDataBuilder.CreateItem(quantity: 10);
        var command = new AdjustItemQuantityCommand(item.Id, -20);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(item.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(item));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public async Task GivenValidDelta_WhenHandling_ThenSaveChangesIsCalled()
    {
        var item = TestDataBuilder.CreateItem(quantity: 100);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(item.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(item));
        _repositoryMock
            .Setup(r => r.UpdateAsync(It.IsAny<InventoryItemAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var result = await _handler.HandleAsync(new AdjustItemQuantityCommand(item.Id, 5), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
