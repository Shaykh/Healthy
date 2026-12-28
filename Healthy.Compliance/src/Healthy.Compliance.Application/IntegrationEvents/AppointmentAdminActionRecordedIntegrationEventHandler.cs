using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;

namespace Healthy.Compliance.Application.IntegrationEvents;

/// <summary>
/// Consomme <c>appointment.admin-action-recorded</c> : ajoute la ligne au journal d'audit (D16, itération 17). Idempotent : la ligne est clée par l'identifiant de l'événement,
/// une livraison en double est ignorée.
/// </summary>
public sealed class AppointmentAdminActionRecordedIntegrationEventHandler(
    IAdminAuditRepository repository,
    ILogger<AppointmentAdminActionRecordedIntegrationEventHandler> logger)
    : IIntegrationEventHandler<AppointmentAdminActionRecordedIntegrationEvent>
{
    public async Task HandleAsync(AppointmentAdminActionRecordedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var entry = AdminAuditEntry.FromEvent(
            AdminAuditEntry.SourceAppointment, integrationEvent.EventId, integrationEvent.ActorId, integrationEvent.ActorRoles, integrationEvent.Action,
            integrationEvent.SubjectKind, integrationEvent.SubjectId, integrationEvent.Reason, integrationEvent.OccurredAt);

        var result = await repository.AppendAsync(entry, cancellationToken);
        if (result.IsSuccess)
            logger.LogInformation("Admin action recorded: Source=appointment, Action={Action}, SubjectKind={SubjectKind}", entry.Action, entry.SubjectKind);
        else if (IntegrationEventFailure.IsDuplicate(result.Error))
            logger.LogInformation("Admin action {EventId} already recorded; skipping (idempotent).", integrationEvent.EventId);
        else
            throw IntegrationEventFailure.ToException(result.Error, $"Failed to record admin action {integrationEvent.EventId}");
    }
}
