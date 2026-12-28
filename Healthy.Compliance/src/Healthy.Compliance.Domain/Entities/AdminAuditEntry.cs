namespace Healthy.Compliance.Domain.Entities;

/// <summary>
/// Ligne du journal d'audit des actions administratives (D14, sécurité § 8) : <b>ajout seul</b>, aucune mise à jour ni suppression applicative
/// (le rôle applicatif n'a pas les droits correspondants sur la table). Alimentée par les événements <c>staff.admin-action-recorded</c> et
/// <c>directory.admin-action-recorded</c>, et directement par les lectures de justificatifs d'un rôle de plateforme.
/// </summary>
public sealed class AdminAuditEntry
{
    /// <summary>Origine : action d'un autre service reçue par événement.</summary>
    public const string SourceStaff = "staff";

    /// <summary>Origine : action de Directory reçue par événement.</summary>
    public const string SourceDirectory = "directory";

    /// <summary>Origine : action du support sur un compte patient, reçue par événement (itération 13, D9).</summary>
    public const string SourcePatient = "patient";

    /// <summary>Origine : consultation d'un paiement en supervision, reçue par événement (itération 17, D15).</summary>
    public const string SourcePayment = "payment";

    /// <summary>Origine : consultation des rendez-vous d'un patient par l'assistance, reçue par événement (itération 17, D16).</summary>
    public const string SourceAppointment = "appointment";

    /// <summary>Origine : lecture d'un justificatif, écrite directement par Compliance.</summary>
    public const string SourceCompliance = "compliance";

    private AdminAuditEntry()
    {
    }

    /// <summary>Identifiant de la ligne.</summary>
    public Guid Id { get; private set; }

    /// <summary>Identifiant Keycloak de l'acteur.</summary>
    public string ActorId { get; private set; } = string.Empty;

    /// <summary>Rôles de plateforme de l'acteur.</summary>
    public string[] ActorRoles { get; private set; } = [];

    /// <summary>Action (<c>verify</c>, <c>reject</c>, <c>suspend</c>, <c>lift-suspension</c>, <c>upsert-referential</c>, <c>support-view</c>, <c>read-document</c>, <c>read-documents</c>, <c>view-payment</c>, <c>support-view-appointments</c>).</summary>
    public string Action { get; private set; } = string.Empty;

    /// <summary>Nature de la ressource (<c>professional</c>, <c>establishment</c>, <c>referential</c>, <c>document</c>, <c>payment</c>).</summary>
    public string SubjectKind { get; private set; } = string.Empty;

    /// <summary>Identifiant de la ressource (ou <c>&lt;kind&gt;/&lt;code&gt;</c> pour un référentiel).</summary>
    public string SubjectId { get; private set; } = string.Empty;

    /// <summary>Motif saisi, jamais d'information de santé.</summary>
    public string? Reason { get; private set; }

    /// <summary>Date (UTC) de l'action chez l'émetteur.</summary>
    public DateTime OccurredAt { get; private set; }

    /// <summary>Date (UTC) d'enregistrement dans le journal.</summary>
    public DateTime RecordedAt { get; private set; }

    /// <summary>Service d'origine (<see cref="SourceStaff"/>, <see cref="SourceDirectory"/>, <see cref="SourceCompliance"/>).</summary>
    public string Source { get; private set; } = string.Empty;

    /// <summary>Identifiant de l'événement d'origine (clé d'idempotence) ; <see langword="null"/> pour une lecture écrite directement.</summary>
    public Guid? SourceEventId { get; private set; }

    /// <summary>Crée une ligne issue d'un événement d'audit d'un autre service.</summary>
    public static AdminAuditEntry FromEvent(
        string source, Guid sourceEventId, string actorId, IEnumerable<string> actorRoles, string action,
        string subjectKind, string subjectId, string? reason, DateTime occurredAt) =>
        new()
        {
            Id = Guid.NewGuid(),
            Source = source,
            SourceEventId = sourceEventId,
            ActorId = actorId,
            ActorRoles = actorRoles.ToArray(),
            Action = action,
            SubjectKind = subjectKind,
            SubjectId = subjectId,
            Reason = reason,
            OccurredAt = occurredAt,
            RecordedAt = DateTime.UtcNow
        };

    /// <summary>Crée une ligne pour l'import d'une version du catalogue CMU (action <c>import-coverage-catalog</c>, itération 14).</summary>
    public static AdminAuditEntry ForCoverageCatalogImport(string actorId, IEnumerable<string> actorRoles, Guid versionId, DateTime occurredAt) =>
        new()
        {
            Id = Guid.NewGuid(),
            Source = SourceCompliance,
            ActorId = actorId,
            ActorRoles = actorRoles.ToArray(),
            Action = "import-coverage-catalog",
            SubjectKind = "coverage-catalog",
            SubjectId = versionId.ToString(),
            OccurredAt = occurredAt,
            RecordedAt = DateTime.UtcNow
        };

    /// <summary>Crée une ligne pour la lecture d'un justificatif par un rôle de plateforme (US-012 critère 1).</summary>
    public static AdminAuditEntry ForDocumentRead(
        string actorId, IEnumerable<string> actorRoles, string action, string subjectKind, string subjectId, DateTime occurredAt) =>
        new()
        {
            Id = Guid.NewGuid(),
            Source = SourceCompliance,
            ActorId = actorId,
            ActorRoles = actorRoles.ToArray(),
            Action = action,
            SubjectKind = subjectKind,
            SubjectId = subjectId,
            OccurredAt = occurredAt,
            RecordedAt = DateTime.UtcNow
        };
}
