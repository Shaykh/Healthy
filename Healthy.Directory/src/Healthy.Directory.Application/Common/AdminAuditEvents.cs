using Healthy.Shared.Application.Identity;
using Healthy.Shared.IntegrationEvents.Directory;

namespace Healthy.Directory.Application.Common;

/// <summary>Construction des événements du journal d'audit des actions administratives (D14, sécurité § 8).</summary>
internal static class AdminAuditEvents
{
    /// <summary>Routing key du journal d'audit de Directory.</summary>
    public const string RoutingKey = "directory.admin-action-recorded";

    /// <summary>Action de l'administration, d'après l'utilisateur courant.</summary>
    public static DirectoryAdminActionRecordedIntegrationEvent Create(
        ICurrentUser user, string action, string subjectKind, string subjectId, string? reason, DateTime occurredAt, Guid? establishmentId = null) => new()
        {
            ActorId = user.Subject ?? string.Empty,
            ActorRoles = user.PlatformRoles.Order(StringComparer.Ordinal).ToList(),
            Action = action,
            SubjectKind = subjectKind,
            SubjectId = subjectId,
            Reason = reason,
            OccurredAt = occurredAt,
            EstablishmentId = establishmentId
        };
}
