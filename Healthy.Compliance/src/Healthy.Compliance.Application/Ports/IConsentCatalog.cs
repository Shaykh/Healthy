namespace Healthy.Compliance.Application.Ports;

/// <summary>Textes et versions de consentement en vigueur (D4) ; l'implémentation lit <c>Consents:CurrentVersions</c> (US-083 les rendra paramétrables, itération 19).</summary>
public interface IConsentCatalog
{
    /// <summary>Textes en vigueur, un par nature.</summary>
    IReadOnlyList<ConsentRequirementOption> Current { get; }

    /// <summary>Version en vigueur de <paramref name="kind"/>, ou <see langword="null"/> si la nature n'a pas de texte en vigueur.</summary>
    string? VersionOf(string kind);
}
