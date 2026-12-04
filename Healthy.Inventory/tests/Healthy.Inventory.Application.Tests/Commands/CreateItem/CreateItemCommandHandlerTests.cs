using Healthy.Inventory.Application.Commands.CreateItem;
using Healthy.Inventory.Application.Tests.Helpers;
using Healthy.Inventory.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;
using Moq;
using Shouldly;
using InventoryItemAggregate = Healthy.Inventory.Domain.Aggregates.InventoryItem;

namespace Healthy.Inventory.Application.Tests.Commands.CreateItem;

public class CreateItemCommandHandlerTests
{
    private readonly Mock<IInventoryItemRepository> _repositoryMock;
    private readonly Mock<IDomainEventDispatcher> _eventDispatcherMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly CreateItemCommandHandler _handler;

    public CreateItemCommandHandlerTests()
    {
        _repositoryMock = new Mock<IInventoryItemRepository>();
        _eventDispatcherMock = new Mock<IDomainEventDispatcher>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _handler = new CreateItemCommandHandler(_repositoryMock.Object, _eventDispatcherMock.Object, _unitOfWorkMock.Object);
    }

    [Fact]
    public async Task GivenValidCommand_WhenHandling_ThenItemIsCreatedAndReturned()
    {
        var command = new CreateItemCommand(
            "MED-001",
            "Bandages",
            "Sterile",
            "Supplies",
            100,
            "pieces",
            10);

        _repositoryMock
            .Setup(r => r.ExistsByItemCodeAsync("MED-001", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(false));

        _repositoryMock
            .Setup(r => r.AddAsync(It.IsAny<InventoryItemAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((InventoryItemAggregate i, CancellationToken _) => Result.Success(i));

        _eventDispatcherMock
            .Setup(e => e.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.ItemCode.ShouldBe("MED-001");
        result.Value.Name.ShouldBe("Bandages");
        result.Value.Category.ShouldBe("Supplies");
        result.Value.Quantity.ShouldBe(100);
    }

    [Fact]
    public async Task GivenExistingItemCode_WhenHandling_ThenReturnsConflict()
    {
        var command = new CreateItemCommand("MED-001", "Bandages", null, "Supplies", 100, "pieces", 10);

        _repositoryMock
            .Setup(r => r.ExistsByItemCodeAsync(It.IsAny<string>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(true));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Conflict);
    }
}
