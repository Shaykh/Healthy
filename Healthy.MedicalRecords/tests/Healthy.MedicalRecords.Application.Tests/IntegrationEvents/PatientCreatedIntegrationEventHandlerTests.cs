using Healthy.MedicalRecords.Application.Commands.CreateMedicalRecord;
using Healthy.MedicalRecords.Application.IntegrationEvents;
using Healthy.MedicalRecords.Application.DTOs;
using Healthy.MedicalRecords.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.Logging;
using Moq;
using Shouldly;
using PermanentIntegrationEventException = Healthy.Shared.Application.Common.PermanentIntegrationEventException;

namespace Healthy.MedicalRecords.Application.Tests.IntegrationEvents;

public class PatientCreatedIntegrationEventHandlerTests
{
    private readonly Mock<IMedicalRecordRepository> _repositoryMock;
    private readonly Mock<ICommandHandler<CreateMedicalRecordCommand, Result<MedicalRecordResponse>>> _createHandlerMock;
    private readonly Mock<ILogger<PatientCreatedIntegrationEventHandler>> _loggerMock;
    private readonly PatientCreatedIntegrationEventHandler _handler;

    public PatientCreatedIntegrationEventHandlerTests()
    {
        _repositoryMock = new Mock<IMedicalRecordRepository>();
        _repositoryMock
            .Setup(r => r.ExistsRegistrationForPatientAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(false));
        _createHandlerMock = new Mock<ICommandHandler<CreateMedicalRecordCommand, Result<MedicalRecordResponse>>>();
        _loggerMock = new Mock<ILogger<PatientCreatedIntegrationEventHandler>>();
        _handler = new PatientCreatedIntegrationEventHandler(_repositoryMock.Object, _createHandlerMock.Object, _loggerMock.Object);
    }

    [Fact]
    public async Task GivenPatientCreatedEvent_WhenHandling_ThenSendsCreateMedicalRecordCommandWithRegistrationType()
    {
        var patientId = Guid.NewGuid();
        var occurredOn = DateTime.UtcNow.AddMinutes(-1);
        var integrationEvent = new PatientCreatedIntegrationEvent
        {
            PatientId = patientId,
            FirstName = "John",
            LastName = "Doe",
            DateOfBirth = new DateOnly(1990, 1, 15),
            Email = "john@example.com",
            PhoneNumber = "+1234567890",
            OccurredOn = occurredOn
        };

        var expectedRecordId = Guid.NewGuid();
        _createHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreateMedicalRecordCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new MedicalRecordResponse
            {
                Id = expectedRecordId,
                PatientId = patientId,
                RecordType = "Registration",
                Title = "Patient registered",
                Content = "Patient registered in the system.",
                RecordDate = occurredOn
            }));

        await _handler.HandleAsync(integrationEvent, CancellationToken.None);

        _createHandlerMock.Verify(
            m => m.HandleAsync(
                It.Is<CreateMedicalRecordCommand>(c =>
                    c.PatientId == patientId &&
                    c.RecordType == "Registration" &&
                    c.Title == "Patient registered" &&
                    c.Content == "Patient registered in the system." &&
                    c.RecordDate == occurredOn),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GivenPatientCreatedEvent_WhenCreateMedicalRecordFailsWithValidation_ThenThrowsPermanentFailure()
    {
        var patientId = Guid.NewGuid();
        var integrationEvent = new PatientCreatedIntegrationEvent
        {
            PatientId = patientId,
            FirstName = "Jane",
            LastName = "Doe",
            DateOfBirth = new DateOnly(1985, 6, 20),
            Email = null,
            PhoneNumber = null,
            OccurredOn = DateTime.UtcNow
        };

        _createHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreateMedicalRecordCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<MedicalRecordResponse>(Error.Validation("Validation failed")));

        await Should.ThrowAsync<PermanentIntegrationEventException>(() => _handler.HandleAsync(integrationEvent, CancellationToken.None));

        _createHandlerMock.Verify(
            m => m.HandleAsync(It.IsAny<CreateMedicalRecordCommand>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    private static PatientCreatedIntegrationEvent NewEvent() => new()
    {
        PatientId = Guid.NewGuid(),
        FirstName = "Jane",
        LastName = "Doe",
        DateOfBirth = new DateOnly(1985, 6, 20),
        OccurredOn = DateTime.UtcNow
    };

    [Theory]
    [InlineData("NotFound")]
    [InlineData("Conflict")]
    [InlineData("Internal")]
    public async Task GivenPatientCreatedEvent_WhenCreateMedicalRecordFailsWithTransientCode_ThenThrowsOrdinaryException(string code)
    {
        _createHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreateMedicalRecordCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<MedicalRecordResponse>(new Error(code, "transient failure")));

        var exception = await Should.ThrowAsync<InvalidOperationException>(() => _handler.HandleAsync(NewEvent(), CancellationToken.None));

        exception.ShouldNotBeOfType<PermanentIntegrationEventException>();
    }

    [Fact]
    public async Task GivenPatientCreatedEvent_WhenCreateMedicalRecordReturnsDuplicate_ThenTreatedAsSuccess()
    {
        _createHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreateMedicalRecordCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<MedicalRecordResponse>(Error.Duplicate("A registration record already exists.")));

        await _handler.HandleAsync(NewEvent(), CancellationToken.None).ShouldNotThrowAsync();
    }

    [Fact]
    public async Task Given_RegistrationRecordAlreadyExists_When_Handling_Then_DoesNotSendCommand()
    {
        var integrationEvent = NewEvent();
        _repositoryMock
            .Setup(r => r.ExistsRegistrationForPatientAsync(integrationEvent.PatientId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(true));

        await _handler.HandleAsync(integrationEvent, CancellationToken.None);

        _createHandlerMock.Verify(m => m.HandleAsync(It.IsAny<CreateMedicalRecordCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_RegistrationCheckFails_When_Handling_Then_ThrowsOrdinaryExceptionSoTheMessageIsRetried()
    {
        var integrationEvent = NewEvent();
        _repositoryMock
            .Setup(r => r.ExistsRegistrationForPatientAsync(integrationEvent.PatientId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<bool>(new Error("Internal", "database unavailable")));

        var exception = await Should.ThrowAsync<InvalidOperationException>(() => _handler.HandleAsync(integrationEvent, CancellationToken.None));

        exception.ShouldNotBeOfType<PermanentIntegrationEventException>();
        _createHandlerMock.Verify(m => m.HandleAsync(It.IsAny<CreateMedicalRecordCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
