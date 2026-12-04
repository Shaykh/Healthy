using Healthy.Patient.Application.Commands.UpdateLastActivityDate;
using Healthy.Patient.Application.Tests.Helpers;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Moq;
using Shouldly;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Application.Tests.Commands.UpdateLastActivityDate;

public class UpdateLastActivityDateCommandHandlerTests
{
    private readonly Mock<IPatientRepository> _repositoryMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly UpdateLastActivityDateCommandHandler _handler;

    public UpdateLastActivityDateCommandHandlerTests()
    {
        _repositoryMock = new Mock<IPatientRepository>();
        _handler = new UpdateLastActivityDateCommandHandler(_repositoryMock.Object, _unitOfWorkMock.Object);
    }

    [Fact]
    public async Task GivenExistingPatient_WhenHandling_ThenLastActivityDateIsUpdatedAndReturned()
    {
        var patient = TestDataBuilder.CreatePatient(firstName: "Jane", lastName: "Doe");
        var command = new UpdateLastActivityDateCommand(patient.Id);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(patient.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(patient));

        _repositoryMock
            .Setup(r => r.UpdateAsync(It.IsAny<PatientAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Id.ShouldBe(patient.Id);
        result.Value.LastActivityDate.ShouldNotBe(default);

        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<PatientAggregate>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenNonExistentPatient_WhenHandling_ThenReturnsNotFound()
    {
        var patientId = Guid.NewGuid();
        var command = new UpdateLastActivityDateCommand(patientId);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(patientId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<PatientAggregate>(Error.NotFound("Patient", patientId)));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<PatientAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GivenRepositoryUpdateFails_WhenHandling_ThenReturnsFailure()
    {
        var patient = TestDataBuilder.CreatePatient();
        var command = new UpdateLastActivityDateCommand(patient.Id);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(patient.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(patient));

        _repositoryMock
            .Setup(r => r.UpdateAsync(It.IsAny<PatientAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure(Error.InvalidOperation("Update failed")));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.InvalidOperation);
    }

    [Fact]
    public async Task GivenExistingPatient_WhenHandling_ThenSaveChangesIsCalled()
    {
        var patient = TestDataBuilder.CreatePatient();

        _repositoryMock
            .Setup(r => r.GetByIdAsync(patient.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(patient));
        _repositoryMock
            .Setup(r => r.UpdateAsync(It.IsAny<PatientAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var result = await _handler.HandleAsync(new UpdateLastActivityDateCommand(patient.Id), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
