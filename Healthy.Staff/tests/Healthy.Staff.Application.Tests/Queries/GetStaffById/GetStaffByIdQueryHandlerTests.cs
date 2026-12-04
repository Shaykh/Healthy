using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.Queries.GetStaffById;
using Healthy.Staff.Application.Tests.Helpers;
using Healthy.Staff.Domain.Repositories;
using Moq;
using Shouldly;
using StaffAggregate = Healthy.Staff.Domain.Aggregates.Staff;

namespace Healthy.Staff.Application.Tests.Queries.GetStaffById;

public class GetStaffByIdQueryHandlerTests
{
    private readonly Mock<IStaffRepository> _repositoryMock;
    private readonly GetStaffByIdQueryHandler _handler;

    public GetStaffByIdQueryHandlerTests()
    {
        _repositoryMock = new Mock<IStaffRepository>();
        _handler = new GetStaffByIdQueryHandler(_repositoryMock.Object);
    }

    [Fact]
    public async Task GivenExistingStaff_WhenHandling_ThenReturnsStaffResponse()
    {
        var staff = TestDataBuilder.CreateStaff();
        var query = new GetStaffByIdQuery(staff.Id);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(staff.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<StaffAggregate>(staff));

        var result = await _handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Id.ShouldBe(staff.Id);
        result.Value.FullName.ShouldBe(staff.FullName);
    }

    [Fact]
    public async Task GivenNonExistentStaff_WhenHandling_ThenReturnsNotFound()
    {
        var staffId = Guid.NewGuid();
        var query = new GetStaffByIdQuery(staffId);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(staffId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<StaffAggregate>(Error.NotFound("Staff", staffId)));

        var result = await _handler.HandleAsync(query, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }
}
