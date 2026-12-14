using Healthy.Shared.Application.Identity;
using Healthy.Shared.IntegrationEvents.Patient;

namespace Healthy.Patient.Application.Accounts;

/// <summary>Construction des événements du journal d'audit des actions de support sur les comptes patients (D9, sécurité § 8).</summary>
internal static class PatientAdminAuditEvents
{
    /// <summary>Routing key du journal d'audit de Patient.</summary>
    public const string RoutingKey = "patient.admin-action-recorded";

    /// <summary>Action de support, d'après l'utilisateur courant ; le motif ne contient jamais de donnée de santé.</summary>
    public static PatientAdminActionRecordedIntegrationEvent Create(ICurrentUser user, string action, string subjectId, string? reason, DateTime occurredAt) => new()
    {
        ActorId = user.Subject ?? string.Empty,
        ActorRoles = user.PlatformRoles.Order(StringComparer.Ordinal).ToList(),
        Action = action,
        SubjectKind = "patient",
        SubjectId = subjectId,
        Reason = reason,
        OccurredAt = occurredAt,
        OccurredOn = occurredAt
    };
}
