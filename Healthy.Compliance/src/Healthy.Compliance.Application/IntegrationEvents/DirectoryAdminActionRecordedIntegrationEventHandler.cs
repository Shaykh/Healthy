using Healthy.Compliance.Domain.Entities;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Directory;
using Microsoft.Extensions.Logging;

namespace Healthy.Compliance.Application.IntegrationEvents;

/// <summary>
/// Consomme <c>directory.admin-action-recorded</c> : ajoute la ligne au journal d'audit (D14). Idempotent : la ligne est clée par l'identifiant de l'événement,
/// une livraison en double est ignorée.
/// </summary>
public sealed class DirectoryAdminActionRecordedIntegrationEventHandler(
    IAdminAuditRepository repository,
    ILogger<DirectoryAdminActionRecordedIntegrationEventHandler> logger)
    : IIntegrationEventHandler<DirectoryAdminActionRecordedIntegrationEvent>
{
    public async Task HandleAsync(DirectoryAdminActionRecordedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var entry = AdminAuditEntry.FromEvent(
            AdminAuditEntry.SourceDirectory, integrationEvent.EventId, integrationEvent.ActorId, integrationEvent.ActorRoles, integrationEvent.Action,
            integrationEvent.SubjectKind, integrationEvent.SubjectId, integrationEvent.Reason, integrationEvent.OccurredAt);

        var result = await repository.AppendAsync(entry, cancellationToken);
        if (result.IsSuccess)
            logger.LogInformation("Admin action recorded: Source=directory, Action={Action}, SubjectKind={SubjectKind}", entry.Action, entry.SubjectKind);
        else if (IntegrationEventFailure.IsDuplicate(result.Error))
            logger.LogInformation("Admin action {EventId} already recorded; skipping (idempotent).", integrationEvent.EventId);
        else
            throw IntegrationEventFailure.ToException(result.Error, $"Failed to record admin action {integrationEvent.EventId}");
    }
}
