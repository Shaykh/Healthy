namespace Healthy.Mobile.Core.Directory;

/// <summary>Vue de la recherche, et bouton de bascule correspondant.</summary>
public enum SearchViewKind
{
    /// <summary>Liste des résultats.</summary>
    List,

    /// <summary>Carte des résultats.</summary>
    Map,
}

/// <summary>
/// Bascule Liste / Carte de la recherche (ANO-14-13, REV-14-012) : comme sur le web (ANO-14-06), seul le bouton de la vue affichée est marqué comme actif
/// (style principal, rempli), l'autre garde le style secondaire. Aucun n'est désactivé.
/// </summary>
public static class SearchViewButtons
{
    /// <summary>Indique si le bouton de la vue <paramref name="button"/> est celui de la vue affichée.</summary>
    /// <param name="button">Vue du bouton.</param>
    /// <param name="showMap">Vrai quand la carte est affichée.</param>
    public static bool IsActive(SearchViewKind button, bool showMap) => (button == SearchViewKind.Map) == showMap;
}
