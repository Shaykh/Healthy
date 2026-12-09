using Healthy.Compliance.Domain.Events;
using Healthy.Shared.Domain.Common;

namespace Healthy.Compliance.Domain.Entities;

/// <summary>
/// Métadonnées d'un justificatif de vérification (D4) : le contenu est sur le stockage objet, sous une clé aléatoire (<see cref="ObjectKey"/>).
/// Un justificatif n'est pas une donnée de santé mais une donnée personnelle sensible (pièce d'identité) : il n'apparaît jamais dans un événement.
/// </summary>
public sealed class VerificationDocument : AggregateRoot
{
    private VerificationDocument()
    {
    }

    /// <summary>Nature du dossier : <see cref="SubjectKinds.Professional"/> ou <see cref="SubjectKinds.Establishment"/>.</summary>
    public string SubjectKind { get; private set; } = string.Empty;

    /// <summary>Identifiant du professionnel ou de l'établissement.</summary>
    public Guid SubjectId { get; private set; }

    /// <summary>Type de justificatif (<see cref="DocumentKinds"/>).</summary>
    public string Kind { get; private set; } = string.Empty;

    /// <summary>Nom de fichier assaini, affiché à la vérificatrice.</summary>
    public string FileName { get; private set; } = string.Empty;

    /// <summary>Type MIME reconnu par la signature du contenu.</summary>
    public string ContentType { get; private set; } = string.Empty;

    /// <summary>Taille en octets.</summary>
    public long SizeBytes { get; private set; }

    /// <summary>Clé de l'objet sur le stockage (identifiant aléatoire, jamais le nom fourni).</summary>
    public string ObjectKey { get; private set; } = string.Empty;

    /// <summary>Identifiant Keycloak de l'utilisateur qui a déposé le justificatif.</summary>
    public string UploadedBy { get; private set; } = string.Empty;

    /// <summary>Date (UTC) du dépôt.</summary>
    public DateTime UploadedAt { get; private set; }

    /// <summary>Crée un justificatif et lève <see cref="VerificationDocumentAddedEvent"/>.</summary>
    /// <param name="kind">Type de justificatif connu.</param>
    /// <param name="subjectId">Professionnel ou établissement.</param>
    /// <param name="fileName">Nom de fichier déjà assaini.</param>
    /// <param name="contentType">Type MIME reconnu.</param>
    /// <param name="sizeBytes">Taille en octets (1 à <see cref="DocumentFileRules.MaxSizeBytes"/>).</param>
    /// <param name="objectKey">Clé de l'objet stocké.</param>
    /// <param name="uploadedBy">Identifiant Keycloak du déposant.</param>
    public static Result<VerificationDocument> Create(
        string kind, Guid subjectId, string fileName, string contentType, long sizeBytes, string objectKey, string uploadedBy)
    {
        if (!DocumentKinds.IsKnown(kind))
            return Result.Failure<VerificationDocument>(ComplianceErrors.UnknownDocumentKind);
        if (sizeBytes > DocumentFileRules.MaxSizeBytes)
            return Result.Failure<VerificationDocument>(ComplianceErrors.FileTooLarge);
        if (subjectId == Guid.Empty || sizeBytes <= 0 || string.IsNullOrWhiteSpace(objectKey) || string.IsNullOrWhiteSpace(fileName))
            return Result.Failure<VerificationDocument>(Error.Validation("A document needs a subject, a file name, a content and an object key."));

        var document = new VerificationDocument
        {
            SubjectKind = DocumentKinds.SubjectKindOf(kind),
            SubjectId = subjectId,
            Kind = kind,
            FileName = fileName,
            ContentType = contentType,
            SizeBytes = sizeBytes,
            ObjectKey = objectKey,
            UploadedBy = uploadedBy,
            UploadedAt = DateTime.UtcNow
        };
        document.RaiseDomainEvent(new VerificationDocumentAddedEvent(document.Id, document.SubjectKind, subjectId, kind));
        return Result.Success(document);
    }
}
