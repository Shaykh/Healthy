namespace Healthy.Shared.IntegrationEvents.Compliance;

/// <summary>
/// Publié (<c>compliance.verification-document-added</c>) lorsqu'un justificatif est déposé (D4). Consommé par Staff (RG-010) et Directory (RG-012),
/// qui ne retiennent que la présence d'un justificatif d'un type donné : ni nom de fichier, ni type MIME, ni emplacement.
/// </summary>
[EventClassification(DataClassification.Internal)]
public sealed record VerificationDocumentAddedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du justificatif.</summary>
    public Guid DocumentId { get; init; }
    /// <summary>Nature du sujet : <c>professional</c> ou <c>establishment</c>.</summary>
    public string SubjectKind { get; init; } = string.Empty;
    /// <summary>Identifiant du professionnel ou de l'établissement.</summary>
    public Guid SubjectId { get; init; }
    /// <summary>Type de justificatif : <c>diploma</c>, <c>order_registration</c>, <c>practice_authorisation</c>, <c>establishment_authorisation</c> ou <c>identity</c>.</summary>
    public string Kind { get; init; } = string.Empty;
}
