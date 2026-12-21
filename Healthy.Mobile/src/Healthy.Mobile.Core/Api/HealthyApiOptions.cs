namespace Healthy.Mobile.Core.Api;

/// <summary>Configuration d'accès à la Gateway (section <see cref="SectionName"/>).</summary>
public sealed class HealthyApiOptions
{
    /// <summary>Nom de la section de configuration.</summary>
    public const string SectionName = "HealthyApi";

#if DEBUG
    /// <summary>URL par défaut : en Debug, la Gateway de développement vue depuis l'émulateur ou le téléphone branché en USB (<see cref="DevelopmentHost"/>).</summary>
    public const string DefaultBaseUrl = "http://" + DevelopmentHost.Name + ":5160";
#else
    /// <summary>URL par défaut : le premier serveur du contrat OpenAPI ; à surcharger par la configuration de l'environnement.</summary>
    public const string DefaultBaseUrl = "https://api.healthy.ci";
#endif

    /// <summary>URL de base de la Gateway, sans barre finale.</summary>
    public string BaseUrl { get; set; } = DefaultBaseUrl;
}
