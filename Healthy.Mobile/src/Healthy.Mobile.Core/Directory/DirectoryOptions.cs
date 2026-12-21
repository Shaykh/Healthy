namespace Healthy.Mobile.Core.Directory;

/// <summary>Configuration de l'annuaire (section <see cref="SectionName"/>) : lien des fiches partagées et tuiles de la carte, jamais de clé (D11, D12).</summary>
public sealed class DirectoryOptions
{
    /// <summary>Nom de la section de configuration.</summary>
    public const string SectionName = "HealthyDirectory";

#if DEBUG
    /// <summary>URL du web patient par défaut : en Debug, le web patient du poste vu depuis l'émulateur ou le téléphone branché en USB (<see cref="DevelopmentHost"/>).</summary>
    public const string DefaultPatientWebBaseUrl = "http://" + DevelopmentHost.Name + ":4201";
#else
    /// <summary>URL du web patient par défaut ; à surcharger par la configuration de l'environnement (<c>HEALTHY_PATIENT_WEB_BASE_URL</c> côté plateforme).</summary>
    public const string DefaultPatientWebBaseUrl = "https://patient.healthy.ci";
#endif

    /// <summary>Gabarit d'URL des tuiles (OpenStreetMap par défaut en développement et en recette ; fournisseur de production à choisir avant l'itération 20).</summary>
    public const string DefaultTileUrlTemplate = "https://tile.openstreetmap.org/{z}/{x}/{y}.png";

    /// <summary>Attribution obligatoire de OpenStreetMap.</summary>
    public const string DefaultTileAttribution = "© OpenStreetMap contributors";

    /// <summary>URL de base du web patient, sans barre finale.</summary>
    public string PatientWebBaseUrl { get; set; } = DefaultPatientWebBaseUrl;

    /// <summary>Gabarit d'URL des tuiles (<c>{z}</c>, <c>{x}</c>, <c>{y}</c>).</summary>
    public string TileUrlTemplate { get; set; } = DefaultTileUrlTemplate;

    /// <summary>Texte d'attribution des tuiles, affiché sur la carte.</summary>
    public string TileAttribution { get; set; } = DefaultTileAttribution;
}
