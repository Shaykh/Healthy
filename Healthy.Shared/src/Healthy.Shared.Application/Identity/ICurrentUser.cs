namespace Healthy.Shared.Application.Identity;

/// <summary>
/// Utilisateur de la requête ou du traitement en cours, lu dans le jeton (D7, itération 11) : identifiant, identifiants métier, rôles du realm,
/// rôles de plateforme et rôles détenus dans l'établissement actif. Aucune donnée de santé : uniquement des identifiants et des rôles.
/// </summary>
public interface ICurrentUser
{
    /// <summary>Indique si l'utilisateur est authentifié (faux hors requête HTTP ou pour une requête anonyme).</summary>
    bool IsAuthenticated { get; }

    /// <summary>Identifiant Keycloak (<c>sub</c>), ou <see langword="null"/> s'il est absent.</summary>
    string? Subject { get; }

    /// <summary>Adresse e-mail du compte (claim <c>email</c>), ou <see langword="null"/> si elle est absente ; jamais journalisée en clair.</summary>
    string? Email { get; }

    /// <summary>Identifiant patient (claim <c>patient_id</c>), ou <see langword="null"/> s'il est absent ou n'est pas un UUID.</summary>
    Guid? PatientId { get; }

    /// <summary>Identifiant professionnel (claim <c>professional_id</c>), ou <see langword="null"/> s'il est absent ou n'est pas un UUID.</summary>
    Guid? ProfessionalId { get; }

    /// <summary>Rôles du realm portés par le jeton (rôles de l'identité).</summary>
    IReadOnlySet<string> RealmRoles { get; }

    /// <summary>
    /// Rôles de plateforme retenus du claim <c>platform_roles</c> : seuls <c>platform_admin</c>, <c>verifier</c>, <c>support</c> et <c>moderator</c> sont conservés
    /// (le claim porte tous les rôles du realm, D5).
    /// </summary>
    IReadOnlySet<string> PlatformRoles { get; }

    /// <summary>Rôles que l'utilisateur détient dans l'établissement actif (claim <c>establishments</c>) ; vide sans établissement actif ou hors appartenance.</summary>
    IReadOnlySet<string> ActiveEstablishmentRoles { get; }
}
