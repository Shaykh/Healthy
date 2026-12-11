using Healthy.Shared.Application.Identity;

namespace Healthy.Compliance.Application;

/// <summary>
/// Constantes d'accès aux justificatifs (D4). L'« administrateur de l'établissement <c>subjectId</c> » s'entend de l'établissement <b>actif</b>
/// de la requête (<c>IAccessGuard.IsActiveEstablishment</c>) dans lequel l'utilisateur détient le rôle <c>establishment_admin</c>.
/// </summary>
internal static class DocumentAccess
{
    /// <summary>Rôle d'établissement requis.</summary>
    public const string EstablishmentAdminRole = "establishment_admin";

    /// <summary>Rôles de plateforme autorisés à lire les justificatifs (<c>verifier</c>, <c>platform_admin</c>) ; leurs lectures sont journalisées.</summary>
    public static readonly string[] PlatformReaderRoles = ["verifier", "platform_admin"];

    /// <summary>Rôles de plateforme de <paramref name="user"/> qui l'autorisent à lire les justificatifs.</summary>
    public static IReadOnlyList<string> PlatformReaderRolesOf(ICurrentUser user) =>
        PlatformReaderRoles.Where(user.PlatformRoles.Contains).ToList();
}
