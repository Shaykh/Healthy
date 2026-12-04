using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;
using Healthy.Staff.Application.Commands.UpdateStaff;
using Healthy.Staff.Application.Tests.Helpers;
using Healthy.Staff.Domain.Repositories;
using Moq;
using Shouldly;
using StaffAggregate = Healthy.Staff.Domain.Aggregates.Staff;

namespace Healthy.Staff.Application.Tests.Commands.UpdateStaff;

public class UpdateStaffCommandHandlerTests
{
    private readonly Mock<IStaffRepository> _repositoryMock;
    private readonly Mock<IDomainEventDispatcher> _eventDispatcherMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly UpdateStaffCommandHandler _handler;

    public UpdateStaffCommandHandlerTests()
    {
        _repositoryMock = new Mock<IStaffRepository>();
        _eventDispatcherMock = new Mock<IDomainEventDispatcher>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _handler = new UpdateStaffCommandHandler(_repositoryMock.Object, _eventDispatcherMock.Object, _unitOfWorkMock.Object);
    }

    [Fact]
    public async Task GivenValidCommand_WhenHandling_ThenStaffIsUpdatedAndReturned()
    {
        var staff = TestDataBuilder.CreateStaff();
        var command = new UpdateStaffCommand(
            staff.Id,
            "Jane",
            "Smith",
            Healthy.Staff.Domain.StaffType.NonMedical,
            "Nurse",
            "ER",
            null,
            null,
            "jane@example.com",
            null);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(staff.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(staff));

        _repositoryMock
            .Setup(r => r.UpdateAsync(It.IsAny<StaffAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((StaffAggregate s, CancellationToken _) => Result.Success());

        _eventDispatcherMock
            .Setup(e => e.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.FirstName.ShouldBe("Jane");
        result.Value.LastName.ShouldBe("Smith");
        result.Value.FullName.ShouldBe("Jane Smith");
        result.Value.Role.ShouldBe("Nurse");
        result.Value.Department.ShouldBe("ER");

        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<StaffAggregate>(), It.IsAny<CancellationToken>()), Times.Once);
        _eventDispatcherMock.Verify(e => e.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenNonExistentStaff_WhenHandling_ThenReturnsNotFound()
    {
        var staffId = Guid.NewGuid();
        var command = new UpdateStaffCommand(staffId, "Jane", "Smith", Healthy.Staff.Domain.StaffType.Medical, "Doctor", "Emergency", null, null, null, null);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(staffId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<StaffAggregate>(Error.NotFound("Staff", staffId)));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<StaffAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
