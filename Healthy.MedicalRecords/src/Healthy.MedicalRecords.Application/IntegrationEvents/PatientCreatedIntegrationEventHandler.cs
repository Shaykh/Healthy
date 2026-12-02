using Healthy.MedicalRecords.Application.Commands.CreateMedicalRecord;
using Healthy.MedicalRecords.Application.DTOs;
using Healthy.MedicalRecords.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.Logging;

namespace Healthy.MedicalRecords.Application.IntegrationEvents;

/// <summary>
/// Handler de <c>PatientCreatedIntegrationEvent</c>, publié par le service Patient.
/// Crée un dossier médical initial de type « Registration » pour que le patient dispose d'un dossier.
/// Idempotent (clé métier : <c>PatientId</c> + type <c>Registration</c>) : si le dossier existe, le message est acquitté sans effet.
/// </summary>
public sealed class PatientCreatedIntegrationEventHandler(
    IMedicalRecordRepository repository,
    ICommandHandler<CreateMedicalRecordCommand, Result<MedicalRecordResponse>> createHandler,
    ILogger<PatientCreatedIntegrationEventHandler> logger)
    : IIntegrationEventHandler<PatientCreatedIntegrationEvent>
{
    public async Task HandleAsync(PatientCreatedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Consumed PatientCreated: PatientId={PatientId}; creating initial registration record.",
            integrationEvent.PatientId);

        var existsResult = await repository.ExistsRegistrationForPatientAsync(integrationEvent.PatientId, cancellationToken);
        if (existsResult.IsFailure)
            throw IntegrationEventFailure.ToException(existsResult.Error, $"Failed to check registration record for patient {integrationEvent.PatientId}");

        if (existsResult.Value)
        {
            logger.LogInformation("Registration record already exists for patient {PatientId}; skipping (idempotent).", integrationEvent.PatientId);
            return;
        }

        var command = new CreateMedicalRecordCommand(
            integrationEvent.PatientId,
            RecordType: "Registration",
            Title: "Patient registered",
            Content: "Patient registered in the system.",
            RecordDate: integrationEvent.OccurredOn);

        var result = await createHandler.HandleAsync(command, cancellationToken);

        if (result.IsSuccess)
            logger.LogInformation("Initial medical record created for patient: RecordId={RecordId}", result.Value.Id);
        else if (IntegrationEventFailure.IsDuplicate(result.Error))
            logger.LogInformation("Registration record already exists for patient {PatientId}; skipping (idempotent).", integrationEvent.PatientId);
        else
            throw IntegrationEventFailure.ToException(result.Error, $"Failed to create initial record for patient {integrationEvent.PatientId}");
    }
}
