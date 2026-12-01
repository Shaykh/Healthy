namespace Healthy.Shared.Infrastructure.Authorization;

/// <summary>
/// Noms des rôles tels qu'ils figurent dans le JWT (rôles du realm Keycloak).
/// À utiliser avec <c>[Authorize(Roles = Roles.Admin)]</c> ou <c>RequireRole(Roles.Doctor)</c>.
/// </summary>
public static class Roles
{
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
}
