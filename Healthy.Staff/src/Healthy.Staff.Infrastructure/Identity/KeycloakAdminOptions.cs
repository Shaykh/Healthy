namespace Healthy.Staff.Infrastructure.Identity;

/// <summary>
/// Configuration de l'accès de Staff à l'API d'administration de Keycloak (section <c>Keycloak:Admin</c>, D7). Le secret du client confidentiel
/// <c>healthy-staff-admin</c> vient de la configuration du déploiement (<c>Keycloak:Admin:ClientSecret</c>) et n'est jamais journalisé.
/// </summary>
public sealed class KeycloakAdminOptions
{
    /// <summary>Nom de la section de configuration.</summary>
    public const string SectionName = "Keycloak:Admin";

    /// <summary><c>Http</c> (défaut, API d'administration de Keycloak) ou <c>Simulator</c> (mémoire, développement et tests ; refusé en Production).</summary>
    public string Provider { get; set; } = "Http";

    /// <summary>URL de base de Keycloak vue du service (réseau interne de la pile), sans barre finale.</summary>
    public string BaseUrl { get; set; } = "http://localhost:8080";

    /// <summary>Realm des professionnels.</summary>
    public string Realm { get; set; } = "professionals";

    /// <summary>Client confidentiel (flux <i>client credentials</i>).</summary>
    public string ClientId { get; set; } = "healthy-staff-admin";

    /// <summary>Secret du client ; vide tant qu'il n'est pas configuré (l'adaptateur refuse alors de s'authentifier).</summary>
    public string ClientSecret { get; set; } = string.Empty;
}
