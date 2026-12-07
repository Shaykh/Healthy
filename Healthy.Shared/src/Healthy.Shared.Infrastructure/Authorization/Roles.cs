namespace Healthy.Shared.Infrastructure.Authorization;

/// <summary>
/// Noms des rôles tels qu'ils figurent dans le JWT : rôles du realm Keycloak, rôles d'établissement du claim <c>establishments</c> (sécurité § 2).
/// À utiliser avec <c>[Authorize(Roles = Roles.Admin)]</c> ou <c>RequireRole(Roles.Doctor)</c>.
/// </summary>
public static class Roles
{
    // Rôles hérités (docs/SECURITE.md, POL-001 à POL-006), conservés temporairement dans le realm « professionals » (D1).

    /// <summary>Administrateur de la plateforme.</summary>
    public const string Admin = "admin";
    /// <summary>Utilisateur authentifié sans rôle de personnel.</summary>
    public const string User = "user";
    /// <summary>Médecin.</summary>
    public const string Doctor = "doctor";
    /// <summary>Infirmier ou infirmière.</summary>
    public const string Nurse = "nurse";
    /// <summary>Personnel d'accueil.</summary>
    public const string Receptionist = "receptionist";
    /// <summary>Personnel de facturation.</summary>
    public const string BillingStaff = "billing_staff";

    // Realm « patients » (sécurité § 2.1).

    /// <summary>Patient (téléphone vérifié par OTP).</summary>
    public const string Patient = "patient";

    // Realm « professionals » (sécurité § 2.2) : rôles du realm.

    /// <summary>Tout compte professionnel (rôle du realm).</summary>
    public const string Professional = "professional";
    /// <summary>Administrateur de la plateforme (exploitant).</summary>
    public const string PlatformAdmin = "platform_admin";
    /// <summary>Vérificateur des professionnels et des établissements (exploitant).</summary>
    public const string Verifier = "verifier";
    /// <summary>Assistance aux comptes, sans donnée de santé (exploitant).</summary>
    public const string Support = "support";
    /// <summary>Modérateur des avis (exploitant, après le MVP).</summary>
    public const string Moderator = "moderator";

    // Realm « professionals » : rôles d'établissement, portés par le claim <c>establishments</c>.

    /// <summary>Professionnel de santé vérifié exerçant dans l'établissement.</summary>
    public const string Practitioner = "practitioner";
    /// <summary>Remplaçant autorisé sur l'agenda d'un praticien.</summary>
    public const string Replacement = "replacement";
    /// <summary>Secrétariat.</summary>
    public const string Secretary = "secretary";
    /// <summary>Accueil.</summary>
    public const string Reception = "reception";
    /// <summary>Facturation de l'établissement.</summary>
    public const string EstablishmentBilling = "establishment_billing";
    /// <summary>Administration de l'établissement.</summary>
    public const string EstablishmentAdmin = "establishment_admin";

    /// <summary>
    /// Rôles de plateforme retenus du claim <c>platform_roles</c> (D5, D7) : le claim porte tous les rôles du realm, les services ne retiennent que ceux-ci.
    /// </summary>
    public static readonly IReadOnlySet<string> PlatformRoles =
        new HashSet<string>(StringComparer.Ordinal) { PlatformAdmin, Verifier, Support, Moderator };
}
