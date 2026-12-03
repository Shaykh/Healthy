using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.Commands.DeleteStaff;
using Healthy.Staff.Application.Tests.Helpers;
using Healthy.Staff.Domain.Repositories;
using Moq;
using Shouldly;
using StaffAggregate = Healthy.Staff.Domain.Aggregates.Staff;

namespace Healthy.Staff.Application.Tests.Commands.DeleteStaff;

public class DeleteStaffCommandHandlerTests
{
    private readonly Mock<IStaffRepository> _repositoryMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly DeleteStaffCommandHandler _handler;

    public DeleteStaffCommandHandlerTests()
    {
        _repositoryMock = new Mock<IStaffRepository>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _handler = new DeleteStaffCommandHandler(_repositoryMock.Object, _unitOfWorkMock.Object);
    }

    [Fact]
    public async Task GivenExistingStaff_WhenHandling_ThenDeletesAndReturnsSuccess()
    {
        var staff = TestDataBuilder.CreateStaff();
        var command = new DeleteStaffCommand(staff.Id);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(staff.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(staff));

        _repositoryMock
            .Setup(r => r.DeleteAsync(It.IsAny<StaffAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _repositoryMock.Verify(r => r.DeleteAsync(staff, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenNonExistentStaff_WhenHandling_ThenReturnsNotFound()
    {
        var staffId = Guid.NewGuid();
        var command = new DeleteStaffCommand(staffId);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(staffId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<StaffAggregate>(Error.NotFound("Staff", staffId)));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
        _repositoryMock.Verify(r => r.DeleteAsync(It.IsAny<StaffAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
