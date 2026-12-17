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

    /// <summary>Version de consentement autre que celle en vigueur (<c>400</c>).</summary>
    public static readonly Error UnknownConsentVersion =
        Error.Validation("compliance.unknown_consent_version", "The consent version is not the one currently in force.");

    /// <summary>Seul un représentant légal accorde ou retire un consentement pour une personne à charge (<c>403</c>, RG-004).</summary>
    public static readonly Error ConsentRequiresLegalRepresentative =
        Error.Forbidden("compliance.consent_requires_legal_representative", "Only a legal representative can grant or revoke a consent for a dependent.");

    /// <summary>Catalogue CMU refusé à l'import (<c>400</c>) ; <paramref name="reason"/> précise la règle violée.</summary>
    public static Error InvalidCoverageCatalog(string reason) =>
        Error.Validation("compliance.invalid_coverage_catalog", $"The coverage catalog is invalid: {reason}.");

    /// <summary>Aucun catalogue CMU importé (<c>404</c>).</summary>
    public static readonly Error CoverageCatalogMissing =
        Error.NotFound("compliance.coverage_catalog_missing", "CoverageCatalog", "current");
}
