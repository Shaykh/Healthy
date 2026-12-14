namespace Healthy.Shared.IntegrationEvents.Patient;

/// <summary>
/// Publié dans la transaction d'une action de support sur un compte patient (journal d'audit). Consommé par Compliance (<c>admin_audit_log</c>). Même structure que <c>staff.admin-action-recorded</c>. Routing key <c>patient.admin-action-recorded</c>.
/// </summary>
[EventClassification(DataClassification.Internal)]
public sealed record PatientAdminActionRecordedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant Keycloak de l'acteur.</summary>
    public string ActorId { get; init; } = string.Empty;
    /// <summary>Rôles de plateforme de l'acteur.</summary>
    public IReadOnlyList<string> ActorRoles { get; init; } = [];
    /// <summary><c>support-view</c> ou <c>support-change-phone</c>.</summary>
    public string Action { get; init; } = string.Empty;
    /// <summary><c>patient</c>.</summary>
    public string SubjectKind { get; init; } = string.Empty;
    /// <summary>Identifiant du patient.</summary>
    public string SubjectId { get; init; } = string.Empty;
    /// <summary>Motif (<c>identityCheck</c> pour un changement de numéro), jamais d'information de santé.</summary>
    public string? Reason { get; init; }
    /// <summary>Date (UTC) de l'action.</summary>
    public DateTime OccurredAt { get; init; }
}
