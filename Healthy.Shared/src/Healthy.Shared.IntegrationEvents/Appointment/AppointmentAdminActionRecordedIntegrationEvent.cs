namespace Healthy.Shared.IntegrationEvents.Appointment;

/// <summary>
/// Publié (<c>appointment.admin-action-recorded</c>) dans la transaction d'une consultation du support (journal d'audit). Consommé par Compliance (<c>admin_audit_log</c>).
/// </summary>
[EventClassification(DataClassification.Internal)]
public sealed record AppointmentAdminActionRecordedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant Keycloak de l'acteur.</summary>
    public string ActorId { get; init; } = string.Empty;
    /// <summary>Rôles de plateforme de l'acteur.</summary>
    public IReadOnlyList<string> ActorRoles { get; init; } = [];
    /// <summary><c>support-view-appointments</c>.</summary>
    public string Action { get; init; } = string.Empty;
    /// <summary><c>patient</c>.</summary>
    public string SubjectKind { get; init; } = string.Empty;
    /// <summary>Identifiant du patient.</summary>
    public string SubjectId { get; init; } = string.Empty;
    /// <summary>Motif facultatif, jamais d'information de santé.</summary>
    public string? Reason { get; init; }
    /// <summary>Date (UTC) de l'action.</summary>
    public DateTime OccurredAt { get; init; }
}
