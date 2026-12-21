using Healthy.Shared.Domain.Common;

namespace Healthy.Patient.Domain.Accounts;

/// <summary>Erreurs métier des comptes patients, avec leurs codes stables <c>&lt;domaine&gt;.&lt;raison&gt;</c> (contrat <c>openapi.yaml</c>, D2).</summary>
public static class PatientErrors
{
    /// <summary>RG-003 : un compte patient est ouvert par une personne d'au moins 18 ans ; un mineur n'existe que comme personne à charge (US-001 critère 4).</summary>
    public static readonly Error Underage = Error.Validation(
        "patient.underage", "An account can only be opened by a person aged 18 or over; add the minor as a dependent from an adult account.");

    /// <summary>RG-001 : le téléphone n'est pas un numéro ivoirien E.164.</summary>
    public static readonly Error InvalidPhone = Error.Validation(
        "patient.invalid_phone", "The phone number must be a Côte d'Ivoire number in E.164 format (+225 followed by 10 digits).");

    /// <summary>RG-001 : le téléphone est déjà celui d'un autre compte actif (US-018 critère 3).</summary>
    public static readonly Error PhoneAlreadyUsed = Error.Conflict(
        "patient.phone_already_used", "This phone number already belongs to another active account.");

    /// <summary>RG-004 : une personne à charge a au plus 2 responsables (US-004 critère 2).</summary>
    public static readonly Error GuardianLimitReached = Error.Conflict(
        "patient.guardian_limit_reached", "A dependent has at most two guardians.");

    /// <summary>RG-003 et RG-004 : le retrait laisserait un mineur sans représentant légal.</summary>
    public static readonly Error LastLegalRepresentative = Error.Conflict(
        "patient.last_legal_representative", "A minor must keep at least one legal representative.");

    /// <summary>RG-007 : le compte est le seul représentant légal d'une personne à charge.</summary>
    public static readonly Error DeletionBlockedByDependent = Error.Conflict(
        "patient.deletion_blocked_by_dependent", "The account is the only legal representative of a dependent; add another guardian first.");

    /// <summary>Une demande de suppression est déjà en cours.</summary>
    public static readonly Error DeletionAlreadyRequested = Error.Conflict(
        "patient.deletion_already_requested", "An account deletion is already pending.");

    /// <summary>Le patient n'a pas de profil (avant le premier <c>updateMyPatientProfile</c>).</summary>
    public static readonly Error ProfileNotFound = Error.NotFound(
        "patient.profile_not_found", "Patient profile", "me");

    /// <summary>Seul un représentant légal modifie une personne à charge (RG-004).</summary>
    public static readonly Error LegalRepresentativeRequired = Error.Forbidden(
        "patient.legal_representative_required", "Only a legal representative can perform this operation.");

    /// <summary>RG-028 : un patient a au plus 50 favoris.</summary>
    public static readonly Error FavoriteLimitReached = Error.Conflict(
        "patient.favorite_limit_reached", "A patient has at most 50 favorites.");

    /// <summary>Le favori n'existe pas ou appartient à un autre patient.</summary>
    public static Error FavoriteNotFound(Guid favoriteId) => Error.NotFound("patient.favorite_not_found", "Favorite", favoriteId);

    /// <summary>La cible est déjà dans les favoris du patient.</summary>
    public static readonly Error FavoriteAlreadyExists = Error.Conflict(
        "patient.favorite_already_exists", "This target is already one of your favorites.");

    /// <summary>La cible est inconnue de l'annuaire ou n'y est pas publiée.</summary>
    public static Error DirectoryTargetNotFound(Guid targetId) => Error.NotFound("directory.not_found", "Directory entry", targetId);

    /// <summary>Couverture invalide (nature inconnue ou numéro manquant).</summary>
    public static Error InvalidCoverage(string reason) => Error.Validation("patient.invalid_coverage", reason);
}
