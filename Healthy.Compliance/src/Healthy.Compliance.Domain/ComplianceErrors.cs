using Healthy.Shared.Domain.Common;

namespace Healthy.Compliance.Domain;

/// <summary>Erreurs du domaine Compliance, avec un code stable <c>compliance.&lt;raison&gt;</c> (contrat : <c>openapi.yaml</c>).</summary>
public static class ComplianceErrors
{
    /// <summary>Type de fichier hors PDF, JPEG et PNG (reconnu par la signature du contenu).</summary>
    public static readonly Error UnsupportedFileType =
        Error.Validation("compliance.unsupported_file_type", "Only PDF, JPEG and PNG files are accepted.");

    /// <summary>Fichier de plus de 10 Mo.</summary>
    public static readonly Error FileTooLarge =
        Error.Validation("compliance.file_too_large", "The file must not exceed 10 MB.");

    /// <summary>Type de justificatif inconnu.</summary>
    public static readonly Error UnknownDocumentKind =
        Error.Validation("compliance.unknown_document_kind", "The document kind is not supported.");

    /// <summary>Justificatif introuvable (ou hors de la portée de l'utilisateur, la ressource n'est pas révélée).</summary>
    public static Error DocumentNotFound(Guid documentId) =>
        Error.NotFound("compliance.document_not_found", "Document", documentId);
}
