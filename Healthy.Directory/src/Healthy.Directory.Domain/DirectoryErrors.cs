using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Domain;

/// <summary>Erreurs métier de Directory, avec leurs codes stables <c>&lt;domaine&gt;.&lt;raison&gt;</c> (contrat <c>openapi.yaml</c>).</summary>
public static class DirectoryErrors
{
    /// <summary>RG-012 : soumission sans site complet.</summary>
    public static readonly Error MissingSite = Error.Validation(
        "directory.missing_site", "The establishment needs at least one complete site (commune, address or landmark, opening hours) to be submitted.");

    /// <summary>RG-012 : soumission sans autorisation d'ouverture ou d'exercice déposée.</summary>
    public static readonly Error MissingAuthorisation = Error.Validation(
        "directory.missing_authorisation", "The opening or practice authorisation must be uploaded before the establishment is submitted.");

    /// <summary>RG-014 : un refus ou une suspension est toujours motivé.</summary>
    public static readonly Error ReasonRequired = Error.Validation(
        "verification.reason_required", "A reason is required.");

    /// <summary>Transition interdite par le cycle de vie du § 3 des spécifications.</summary>
    public static Error InvalidTransition(EstablishmentStatus from, string action) => Error.InvalidOperation(
        "directory.invalid_transition", $"The action '{action}' is not allowed on an establishment in status '{from.ToCode()}'.");

    /// <summary>Type d'établissement inconnu.</summary>
    public static Error InvalidKind(string kind) => Error.Validation(
        "directory.invalid_kind", $"Unknown establishment kind '{kind}'.");

    /// <summary>Nom d'établissement absent.</summary>
    public static readonly Error InvalidName = Error.Validation("directory.invalid_name", "The establishment name is required.");

    /// <summary>Établissement introuvable (ou hors portée : même réponse, sécurité § 1 point 4).</summary>
    public static Error EstablishmentNotFound(Guid id) => Error.NotFound("directory.establishment_not_found", "Establishment", id);

    /// <summary>D11, US-019 critère 1 : un paramètre est hors des bornes de la plateforme.</summary>
    public static Error SettingOutOfBounds(string setting, string bounds) => Error.Validation(
        "directory.setting_out_of_bounds", $"The setting '{setting}' is out of bounds ({bounds}).");

    /// <summary>Site invalide (nom, commune ou position).</summary>
    public static Error InvalidSite(string message) => Error.Validation("directory.invalid_site", message);

    /// <summary>Genre de référentiel inconnu.</summary>
    public static Error UnknownReferentialKind(string kind) => Error.NotFound(
        "directory.referential_kind_not_found", "Referential", kind);

    /// <summary>Entrée de référentiel invalide (code, libellé, parent).</summary>
    public static Error InvalidReferentialItem(string message) => Error.Validation("directory.invalid_referential_item", message);

    /// <summary>Recherche invalide (bornes, position incomplète, tri par distance sans position) : <c>400</c> <c>directory.invalid_search</c>.</summary>
    public static Error InvalidSearch(string message) => Error.Validation("directory.invalid_search", message);

    /// <summary>Fiche publique non publiée ou inconnue : <c>404</c> <c>directory.not_found</c> (même réponse dans les deux cas).</summary>
    public static Error PublicProfileNotFound(Guid id) => Error.NotFound("directory.not_found", "Directory entry", id);
}
