using Healthy.Shared.Application.Identity;
using Healthy.Shared.IntegrationEvents.Staff;

namespace Healthy.Staff.Application.Common;

/// <summary>Construction des événements du journal d'audit des actions administratives de Staff (D14, sécurité § 8).</summary>
internal static class AdminAuditEvents
{
    /// <summary>Routing key du journal d'audit de Staff.</summary>
    public const string RoutingKey = "staff.admin-action-recorded";

    /// <summary>Action de l'administration, d'après l'utilisateur courant.</summary>
    public static StaffAdminActionRecordedIntegrationEvent Create(ICurrentUser user, string action, string subjectKind, string subjectId, string? reason, DateTime occurredAt) => new()
    {
        ActorId = user.Subject ?? string.Empty,
        ActorRoles = user.PlatformRoles.Order(StringComparer.Ordinal).ToList(),
        Action = action,
        SubjectKind = subjectKind,
        SubjectId = subjectId,
        Reason = reason,
        OccurredAt = occurredAt,
        OccurredOn = occurredAt
    };
}
