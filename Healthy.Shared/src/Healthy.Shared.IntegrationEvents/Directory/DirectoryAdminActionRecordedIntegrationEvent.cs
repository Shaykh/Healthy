namespace Healthy.Shared.IntegrationEvents.Directory;

/// <summary>
/// Publié (<c>directory.admin-action-recorded</c>) dans la transaction d'une action administrative de Directory (journal d'audit, D14).
/// Consommé par Compliance (<c>admin_audit_log</c>, ajout seul). Même structure que <c>staff.admin-action-recorded</c>.
/// </summary>
[EventClassification(DataClassification.Internal)]
public sealed record DirectoryAdminActionRecordedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant Keycloak de l'acteur.</summary>
    public string ActorId { get; init; } = string.Empty;
    /// <summary>Rôles de plateforme de l'acteur.</summary>
    public IReadOnlyList<string> ActorRoles { get; init; } = [];
    /// <summary>Action : <c>verify</c>, <c>reject</c>, <c>suspend</c>, <c>lift-suspension</c>, <c>upsert-referential</c> ou <c>support-view</c>.</summary>
    public string Action { get; init; } = string.Empty;
    /// <summary>Nature de la ressource : <c>professional</c>, <c>establishment</c> ou <c>referential</c>.</summary>
    public string SubjectKind { get; init; } = string.Empty;
    /// <summary>Identifiant de la ressource (ou <c>&lt;kind&gt;/&lt;code&gt;</c> pour un référentiel).</summary>
    public string SubjectId { get; init; } = string.Empty;
    /// <summary>Motif saisi, jamais d'information de santé.</summary>
    public string? Reason { get; init; }
    /// <summary>Date (UTC) de l'action.</summary>
    public DateTime OccurredAt { get; init; }
}
