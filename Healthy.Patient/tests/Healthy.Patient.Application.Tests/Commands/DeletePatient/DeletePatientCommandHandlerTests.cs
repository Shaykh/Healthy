using Healthy.Patient.Application.Commands.DeletePatient;
using Healthy.Patient.Application.Tests.Helpers;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Moq;
using Shouldly;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Application.Tests.Commands.DeletePatient;

public class DeletePatientCommandHandlerTests
{
    private readonly Mock<IPatientRepository> _repositoryMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly DeletePatientCommandHandler _handler;

    public DeletePatientCommandHandlerTests()
    {
        _repositoryMock = new Mock<IPatientRepository>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _handler = new DeletePatientCommandHandler(_repositoryMock.Object, _unitOfWorkMock.Object);
    }

    [Fact]
    public async Task GivenExistingPatient_WhenHandling_ThenPatientIsDeleted()
    {
        var patient = TestDataBuilder.CreatePatient();
        var command = new DeletePatientCommand(patient.Id);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(patient.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(patient));

        _repositoryMock
            .Setup(r => r.DeleteAsync(It.IsAny<PatientAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _repositoryMock.Verify(r => r.DeleteAsync(patient, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenNonExistentPatient_WhenHandling_ThenReturnsNotFound()
    {
        var patientId = Guid.NewGuid();
        var command = new DeletePatientCommand(patientId);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(patientId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<PatientAggregate>(Error.NotFound("Patient", patientId)));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
        _repositoryMock.Verify(r => r.DeleteAsync(It.IsAny<PatientAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GivenRepositoryDeleteFails_WhenHandling_ThenReturnsFailure()
    {
        var patient = TestDataBuilder.CreatePatient();
        var command = new DeletePatientCommand(patient.Id);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(patient.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(patient));

        _repositoryMock
            .Setup(r => r.DeleteAsync(It.IsAny<PatientAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure(Error.InvalidOperation("Delete failed")));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.InvalidOperation);
    }
}
