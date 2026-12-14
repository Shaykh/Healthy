using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.Logging;

namespace Healthy.Compliance.Application.IntegrationEvents;

/// <summary>
/// Consomme <c>patient.admin-action-recorded</c> : ajoute la ligne au journal d'audit (D9, itération 13). Idempotent : la ligne est clée par l'identifiant de l'événement,
/// une livraison en double est ignorée.
/// </summary>
public sealed class PatientAdminActionRecordedIntegrationEventHandler(
    IAdminAuditRepository repository,
    ILogger<PatientAdminActionRecordedIntegrationEventHandler> logger)
    : IIntegrationEventHandler<PatientAdminActionRecordedIntegrationEvent>
{
    public async Task HandleAsync(PatientAdminActionRecordedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var entry = AdminAuditEntry.FromEvent(
            AdminAuditEntry.SourcePatient, integrationEvent.EventId, integrationEvent.ActorId, integrationEvent.ActorRoles, integrationEvent.Action,
            integrationEvent.SubjectKind, integrationEvent.SubjectId, integrationEvent.Reason, integrationEvent.OccurredAt);

        var result = await repository.AppendAsync(entry, cancellationToken);
        if (result.IsSuccess)
            logger.LogInformation("Admin action recorded: Source=patient, Action={Action}, SubjectKind={SubjectKind}", entry.Action, entry.SubjectKind);
        else if (IntegrationEventFailure.IsDuplicate(result.Error))
            logger.LogInformation("Admin action {EventId} already recorded; skipping (idempotent).", integrationEvent.EventId);
        else
            throw IntegrationEventFailure.ToException(result.Error, $"Failed to record admin action {integrationEvent.EventId}");
    }
}
