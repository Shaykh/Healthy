namespace Healthy.Mobile.Core.Directory;

/// <summary>Liens de partage des fiches publiques du web patient (US-026, D11) ; la fiche s'ouvre sans compte, sans aperçu de lien (rendu côté client).</summary>
public static class ShareLinks
{
    /// <summary>Lien de la fiche d'un praticien.</summary>
    public static string Professional(string baseUrl, Guid id) => $"{baseUrl.TrimEnd('/')}/directory/professionals/{id}";

    /// <summary>Lien de la fiche d'un établissement.</summary>
    public static string Establishment(string baseUrl, Guid id) => $"{baseUrl.TrimEnd('/')}/directory/establishments/{id}";

    /// <summary>Lien de la fiche de la cible d'un résultat ou d'un favori.</summary>
    public static string For(string baseUrl, string kind, Guid id) =>
        kind == DirectoryKinds.Establishment ? Establishment(baseUrl, id) : Professional(baseUrl, id);
}
