namespace Healthy.Compliance.Application;

/// <summary>
/// Textes et versions de consentement en vigueur (<c>Consents:CurrentVersions</c>, D4), en attendant les textes légaux paramétrables (US-083, itération 19).
/// Un consentement n'est accepté que pour la version en vigueur de sa nature.
/// </summary>
public sealed class ConsentOptions
{
    /// <summary>Nom de la section de configuration.</summary>
    public const string SectionName = "Consents";

    /// <summary>Textes en vigueur, un par nature de consentement.</summary>
    public List<ConsentRequirementOption> CurrentVersions { get; set; } = [];

    /// <summary>Version en vigueur de <paramref name="kind"/>, ou <see langword="null"/> si la nature n'a pas de texte en vigueur.</summary>
    public string? VersionOf(string kind) =>
        CurrentVersions.FirstOrDefault(c => string.Equals(c.Kind, kind, StringComparison.Ordinal))?.Version;
}

/// <summary>Texte de consentement en vigueur.</summary>
public sealed class ConsentRequirementOption
{
    /// <summary>Nature (<c>terms_of_use</c>, <c>data_processing</c>).</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>Version du texte (ex. <c>2026-12</c>).</summary>
    public string Version { get; set; } = string.Empty;

    /// <summary>Vrai si le consentement est requis pour dépasser la recherche (RG-009).</summary>
    public bool Required { get; set; }

    /// <summary>Texte affiché au patient.</summary>
    public string Text { get; set; } = string.Empty;
}
