namespace Healthy.Mobile.Core.Authentication;

/// <summary>Configuration de la connexion au realm <c>patients</c> (section <see cref="SectionName"/>).</summary>
public sealed class HealthyAuthOptions
{
    /// <summary>Nom de la section de configuration.</summary>
    public const string SectionName = "HealthyAuth";

#if DEBUG
    /// <summary>
    /// Realm <c>patients</c> de la pile de développement vu depuis l'émulateur ou le téléphone branché en USB (<see cref="DevelopmentHost"/>). L'émetteur des
    /// jetons est celui que Keycloak annonce : pour l'émulateur, la pile se démarre avec <c>KC_HOSTNAME=http://10.0.2.2:8080</c> ; pour le téléphone, la valeur
    /// par défaut <c>http://localhost:8080</c> convient (voir README de Healthy.Mobile).
    /// </summary>
    public const string DefaultAuthority = "http://" + DevelopmentHost.Name + ":8080/realms/patients";
#else
    /// <summary>Realm <c>patients</c> du contrat OpenAPI (<c>securitySchemes</c>) ; à surcharger par la configuration de l'environnement.</summary>
    public const string DefaultAuthority = "https://auth.healthy.ci/realms/patients";
#endif

    /// <summary>Identifiant du client public du realm (PKCE S256, code d'autorisation seulement).</summary>
    public const string DefaultClientId = "healthy-patient-mobile";

    /// <summary>Schéma de redirection enregistré dans le client Keycloak (Android et iOS).</summary>
    public const string DefaultRedirectUri = "ci.healthy.seneya.patient://callback";

    /// <summary>URL du realm (sans barre finale).</summary>
    public string Authority { get; set; } = DefaultAuthority;

    /// <summary>Identifiant du client.</summary>
    public string ClientId { get; set; } = DefaultClientId;

    /// <summary>URI de redirection.</summary>
    public string RedirectUri { get; set; } = DefaultRedirectUri;

    /// <summary>Portées demandées : <c>offline_access</c> donne le jeton de rafraîchissement de 90 jours glissants (NFR-014).</summary>
    public string Scope { get; set; } = "openid offline_access";
}
