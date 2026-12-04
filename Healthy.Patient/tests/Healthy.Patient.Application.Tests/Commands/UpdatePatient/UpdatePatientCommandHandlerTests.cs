using Healthy.Patient.Application.Commands.UpdatePatient;
using Healthy.Patient.Application.Tests.Helpers;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;
using Moq;
using Shouldly;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Application.Tests.Commands.UpdatePatient;

public class UpdatePatientCommandHandlerTests
{
    private readonly Mock<IPatientRepository> _repositoryMock;
    private readonly Mock<IDomainEventDispatcher> _eventDispatcherMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly UpdatePatientCommandHandler _handler;

    public UpdatePatientCommandHandlerTests()
    {
        _repositoryMock = new Mock<IPatientRepository>();
        _eventDispatcherMock = new Mock<IDomainEventDispatcher>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _handler = new UpdatePatientCommandHandler(_repositoryMock.Object, _eventDispatcherMock.Object, _unitOfWorkMock.Object);
    }

    [Fact]
    public async Task GivenValidCommand_WhenHandling_ThenPatientIsUpdatedAndReturned()
    {
        var patient = TestDataBuilder.CreatePatient(firstName: "John", lastName: "Doe");
        var command = new UpdatePatientCommand(
            patient.Id,
            "Jane",
            "Smith",
            new DateOnly(1992, 3, 10),
            "jane@example.com",
            "+1234567890");

        _repositoryMock
            .Setup(r => r.GetByIdAsync(patient.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(patient));

        _repositoryMock
            .Setup(r => r.UpdateAsync(It.IsAny<PatientAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        _eventDispatcherMock
            .Setup(e => e.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Id.ShouldBe(patient.Id);
        result.Value.FirstName.ShouldBe("Jane");
        result.Value.LastName.ShouldBe("Smith");
        result.Value.FullName.ShouldBe("Jane Smith");
        result.Value.Email.ShouldBe("jane@example.com");
        result.Value.PhoneNumber.ShouldBe("+1234567890");

        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<PatientAggregate>(), It.IsAny<CancellationToken>()), Times.Once);
        _eventDispatcherMock.Verify(e => e.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenNonExistentPatient_WhenHandling_ThenReturnsNotFound()
    {
        var patientId = Guid.NewGuid();
        var command = new UpdatePatientCommand(patientId, "Jane", "Smith", new DateOnly(1992, 3, 10));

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
        var command = new UpdatePatientCommand(patient.Id, "Jane", "Smith", new DateOnly(1992, 3, 10));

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
    public async Task GivenInvalidFirstName_WhenHandling_ThenReturnsValidationError()
    {
        var patient = TestDataBuilder.CreatePatient();
        var command = new UpdatePatientCommand(patient.Id, "", "Smith", new DateOnly(1992, 3, 10));

        _repositoryMock
            .Setup(r => r.GetByIdAsync(patient.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(patient));

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<PatientAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
