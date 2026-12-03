using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.Queries.GetStaff;
using Healthy.Staff.Application.Tests.Helpers;
using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;
using Moq;
using Shouldly;
using StaffAggregate = Healthy.Staff.Domain.Aggregates.Staff;

namespace Healthy.Staff.Application.Tests.Queries.GetStaff;

public class GetStaffQueryHandlerTests
{
    private readonly Mock<IStaffRepository> _repositoryMock;
    private readonly GetStaffQueryHandler _handler;

    public GetStaffQueryHandlerTests()
    {
        _repositoryMock = new Mock<IStaffRepository>();
        _handler = new GetStaffQueryHandler(_repositoryMock.Object);
    }

    [Fact]
    public async Task GivenNoFilters_WhenHandling_ThenReturnsPaginatedList()
    {
        var staff = TestDataBuilder.CreateStaff();
        var query = new GetStaffQuery(Page: 1, PageSize: 20);

        _repositoryMock
            .Setup(r => r.GetAsync(null, null, null, 1, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<StaffAggregate>>(new[] { staff }));

        _repositoryMock
            .Setup(r => r.GetTotalCountAsync(null, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(1));

        var result = await _handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Items.Count.ShouldBe(1);
        result.Value.Page.ShouldBe(1);
        result.Value.PageSize.ShouldBe(20);
        result.Value.TotalCount.ShouldBe(1);
        result.Value.Items[0].Id.ShouldBe(staff.Id);
    }

    [Fact]
    public async Task GivenSearchAndFilters_WhenHandling_ThenSendsCorrectParamsToRepository()
    {
        var query = new GetStaffQuery(Search: "john", StaffType: StaffType.Medical, Role: "Doctor", Page: 2, PageSize: 10);

        _repositoryMock
            .Setup(r => r.GetAsync("john", StaffType.Medical, "Doctor", 2, 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<StaffAggregate>>([]));

        _repositoryMock
            .Setup(r => r.GetTotalCountAsync("john", StaffType.Medical, "Doctor", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(0));

        var result = await _handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.TotalCount.ShouldBe(0);
        _repositoryMock.Verify(r => r.GetAsync("john", StaffType.Medical, "Doctor", 2, 10, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenRepositoryFails_WhenHandling_ThenReturnsFailure()
    {
        var query = new GetStaffQuery();

        _repositoryMock
            .Setup(r => r.GetAsync(It.IsAny<string?>(), It.IsAny<StaffType?>(), It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<IEnumerable<StaffAggregate>>(Error.Internal("DB error")));

        var result = await _handler.HandleAsync(query, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Internal);
    }
}
