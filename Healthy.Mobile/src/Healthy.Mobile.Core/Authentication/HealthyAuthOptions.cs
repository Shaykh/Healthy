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

    /// <summary>Identifiant du client public de l'application Seneya Pro (realm <c>professionals</c>, PKCE S256, code d'autorisation seulement).</summary>
    public const string ProfessionalClientId = "healthy-pro-mobile";

    /// <summary>Schéma de redirection du client de Seneya Pro.</summary>
    public const string ProfessionalRedirectUri = "ci.healthy.seneya.pro://callback";

    /// <summary>
    /// Options de Seneya Pro (D12) : realm <c>professionals</c>, client public <see cref="ProfessionalClientId"/>, portée <c>openid</c> <b>sans</b>
    /// <c>offline_access</c> (REV-11-004 : pas de jeton hors ligne, la session ne dépasse pas les 12 heures du realm). La section de configuration
    /// <see cref="SectionName"/> peut surcharger chaque valeur (<c>Authority</c> du realm de l'environnement).
    /// </summary>
    public static HealthyAuthOptions ForProfessionals() => new()
    {
        Authority = DefaultAuthority[..DefaultAuthority.LastIndexOf('/')] + "/professionals",
        ClientId = ProfessionalClientId,
        RedirectUri = ProfessionalRedirectUri,
        Scope = "openid",
        SessionStorageKey = "healthy.pro.session",
    };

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

    /// <summary>Clé du magasin sécurisé où la session est mémorisée : propre à chaque application (la session Patient existante garde sa clé).</summary>
    public string SessionStorageKey { get; set; } = "healthy.session";

    /// <summary>Portées demandées : <c>offline_access</c> donne le jeton de rafraîchissement de 90 jours glissants (NFR-014).</summary>
    public string Scope { get; set; } = "openid offline_access";
}
