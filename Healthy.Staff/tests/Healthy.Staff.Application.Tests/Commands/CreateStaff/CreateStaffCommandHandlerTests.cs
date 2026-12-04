using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;
using Healthy.Staff.Application.Commands.CreateStaff;
using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;
using Moq;
using Shouldly;
using StaffAggregate = Healthy.Staff.Domain.Aggregates.Staff;

namespace Healthy.Staff.Application.Tests.Commands.CreateStaff;

public class CreateStaffCommandHandlerTests
{
    private readonly Mock<IStaffRepository> _repositoryMock;
    private readonly Mock<IDomainEventDispatcher> _eventDispatcherMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly CreateStaffCommandHandler _handler;

    public CreateStaffCommandHandlerTests()
    {
        _repositoryMock = new Mock<IStaffRepository>();
        _eventDispatcherMock = new Mock<IDomainEventDispatcher>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _handler = new CreateStaffCommandHandler(_repositoryMock.Object, _eventDispatcherMock.Object, _unitOfWorkMock.Object);
    }

    [Fact]
    public async Task GivenValidCommand_WhenHandling_ThenStaffIsCreatedAndReturned()
    {
        var command = new CreateStaffCommand("Jane", "Smith", StaffType.Medical, "Doctor", "Emergency", null, null, "jane@example.com", null);

        _repositoryMock
            .Setup(r => r.GetNextEmployeeNumberInYearAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(1));

        _repositoryMock
            .Setup(r => r.ExistsByEmployeeNumberAsync(It.IsAny<string>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(false));

        _repositoryMock
            .Setup(r => r.AddAsync(It.IsAny<StaffAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((StaffAggregate s, CancellationToken _) => Result.Success(s));

        _eventDispatcherMock
            .Setup(e => e.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.FirstName.ShouldBe("Jane");
        result.Value.LastName.ShouldBe("Smith");
        result.Value.FullName.ShouldBe("Jane Smith");
        result.Value.Role.ShouldBe("Doctor");
        result.Value.Department.ShouldBe("Emergency");
        result.Value.EmployeeNumber.ShouldNotBeNullOrEmpty();
        result.Value.EmployeeNumber.ShouldStartWith("EMP-");

        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<StaffAggregate>(), It.IsAny<CancellationToken>()), Times.Once);
        _eventDispatcherMock.Verify(e => e.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenEmployeeNumberAlreadyExists_WhenHandling_ThenReturnsConflict()
    {
        var command = new CreateStaffCommand("Jane", "Smith", StaffType.Medical, "Doctor", "Emergency", null, null, null, null);

        _repositoryMock
            .Setup(r => r.GetNextEmployeeNumberInYearAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(1));

        _repositoryMock
            .Setup(r => r.ExistsByEmployeeNumberAsync(It.IsAny<string>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(true));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Conflict);
        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<StaffAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
