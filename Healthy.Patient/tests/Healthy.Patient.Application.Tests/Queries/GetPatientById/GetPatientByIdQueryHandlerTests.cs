using Healthy.Patient.Application.Queries.GetPatientById;
using Healthy.Patient.Application.Tests.Helpers;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Domain.Common;
using Moq;
using Shouldly;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Application.Tests.Queries.GetPatientById;

public class GetPatientByIdQueryHandlerTests
{
    private readonly Mock<IPatientRepository> _repositoryMock;
    private readonly GetPatientByIdQueryHandler _handler;

    public GetPatientByIdQueryHandlerTests()
    {
        _repositoryMock = new Mock<IPatientRepository>();
        _handler = new GetPatientByIdQueryHandler(_repositoryMock.Object);
    }

    [Fact]
    public async Task GivenValidPatientId_WhenQuerying_ThenReturnsPatientDto()
    {
        var patient = TestDataBuilder.CreatePatient(firstName: "Jane", lastName: "Doe");
        var query = new GetPatientByIdQuery(patient.Id);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(patient.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(patient));

        var result = await _handler.HandleAsync(query, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Id.ShouldBe(patient.Id);
        result.Value.FirstName.ShouldBe("Jane");
        result.Value.LastName.ShouldBe("Doe");
        result.Value.FullName.ShouldBe("Jane Doe");
        result.Value.PatientNumber.ShouldBe(patient.PatientNumber);
        result.Value.DateOfBirth.ShouldBe(patient.DateOfBirth);
    }

    [Fact]
    public async Task GivenNonExistentPatientId_WhenQuerying_ThenReturnsNotFound()
    {
        var patientId = Guid.NewGuid();
        var query = new GetPatientByIdQuery(patientId);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(patientId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<PatientAggregate>(Error.NotFound("Patient", patientId)));

        var result = await _handler.HandleAsync(query, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }
}
