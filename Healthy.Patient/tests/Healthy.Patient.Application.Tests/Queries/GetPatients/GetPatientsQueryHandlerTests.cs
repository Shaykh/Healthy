using Healthy.Patient.Application.Queries.GetPatients;
using Healthy.Patient.Application.Tests.Helpers;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Domain.Common;
using Moq;
using Shouldly;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Application.Tests.Queries.GetPatients;

public class GetPatientsQueryHandlerTests
{
    private readonly Mock<IPatientRepository> _repositoryMock;
    private readonly GetPatientsQueryHandler _handler;

    public GetPatientsQueryHandlerTests()
    {
        _repositoryMock = new Mock<IPatientRepository>();
        _handler = new GetPatientsQueryHandler(_repositoryMock.Object);
    }

    [Fact]
    public async Task GivenValidQuery_WhenHandling_ThenReturnsPaginatedList()
    {
        var patient1 = TestDataBuilder.CreatePatient(firstName: "Alice", patientNumber: "PAT-2025-00001");
        var patient2 = TestDataBuilder.CreatePatient(firstName: "Bob", patientNumber: "PAT-2025-00002");
        var patients = new List<PatientAggregate> { patient1, patient2 };
        var query = new GetPatientsQuery(Search: null, Page: 1, PageSize: 20);

        _repositoryMock
            .Setup(r => r.GetAsync(null, 1, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<PatientAggregate>>(patients));

        _repositoryMock
            .Setup(r => r.GetTotalCountAsync(null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(2));

        var result = await _handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Items.Count.ShouldBe(2);
        result.Value.Page.ShouldBe(1);
        result.Value.PageSize.ShouldBe(20);
        result.Value.TotalCount.ShouldBe(2);
        result.Value.Items[0].FirstName.ShouldBe("Alice");
        result.Value.Items[1].FirstName.ShouldBe("Bob");
    }

    [Fact]
    public async Task GivenSearchTerm_WhenHandling_ThenCallsRepositoryWithSearch()
    {
        var patients = new List<PatientAggregate>();
        var query = new GetPatientsQuery(Search: "John", Page: 1, PageSize: 10);

        _repositoryMock
            .Setup(r => r.GetAsync("John", 1, 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<PatientAggregate>>(patients));

        _repositoryMock
            .Setup(r => r.GetTotalCountAsync("John", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(0));

        var result = await _handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Items.Count.ShouldBe(0);
        _repositoryMock.Verify(r => r.GetAsync("John", 1, 10, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenRepositoryGetFails_WhenHandling_ThenReturnsFailure()
    {
        var query = new GetPatientsQuery();

        _repositoryMock
            .Setup(r => r.GetAsync(It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<IEnumerable<PatientAggregate>>(Error.InvalidOperation("DB error")));

        var result = await _handler.HandleAsync(query, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.InvalidOperation);
    }

    [Fact]
    public async Task GivenTotalCountFails_WhenHandling_ThenUsesItemsCountAsTotalCount()
    {
        var patient = TestDataBuilder.CreatePatient();
        var patients = new List<PatientAggregate> { patient };
        var query = new GetPatientsQuery();

        _repositoryMock
            .Setup(r => r.GetAsync(It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<PatientAggregate>>(patients));

        _repositoryMock
            .Setup(r => r.GetTotalCountAsync(It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<int>(Error.InvalidOperation("Count failed")));

        var result = await _handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.TotalCount.ShouldBe(1); // Fallback to items count
    }
}
