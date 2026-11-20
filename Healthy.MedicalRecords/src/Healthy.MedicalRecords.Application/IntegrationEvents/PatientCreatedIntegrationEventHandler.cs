using Healthy.MedicalRecords.Application.Commands.CreateMedicalRecord;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Patient;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.MedicalRecords.Application.IntegrationEvents;

/// <summary>
/// Handles PatientCreatedIntegrationEvent from the Patient service.
/// Creates an initial "Registration" medical record so the patient has a chart.
/// </summary>
public sealed class PatientCreatedIntegrationEventHandler(
    IMediator mediator,
    ILogger<PatientCreatedIntegrationEventHandler> logger)
    : IIntegrationEventHandler<PatientCreatedIntegrationEvent>
{
    public async Task HandleAsync(PatientCreatedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Consumed PatientCreated: PatientId={PatientId}; creating initial registration record.",
            integrationEvent.PatientId);

        var command = new CreateMedicalRecordCommand(
            integrationEvent.PatientId,
            RecordType: "Registration",
            Title: "Patient registered",
            Content: "Patient registered in the system.",
            RecordDate: integrationEvent.OccurredOn);

        var result = await mediator.Send(command, cancellationToken);

        if (result.IsSuccess)
            logger.LogInformation("Initial medical record created for patient: RecordId={RecordId}", result.Value.Id);
        else if (IntegrationEventFailure.IsDuplicate(result.Error))
            logger.LogInformation("Registration record already exists for patient {PatientId}; skipping (idempotent).", integrationEvent.PatientId);
        else
            throw IntegrationEventFailure.ToException(result.Error, $"Failed to create initial record for patient {integrationEvent.PatientId}");
    }
}
