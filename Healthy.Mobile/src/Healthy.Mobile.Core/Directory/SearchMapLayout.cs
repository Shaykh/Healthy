namespace Healthy.Mobile.Core.Directory;

/// <summary>
/// Mise en page de la recherche en vue carte (ANO-14-13) : le panneau de recherche, allégé, prend sa hauteur naturelle, sans défilement, et la carte
/// le reste de l'écran. Il n'est limité (et défile alors) que si la carte n'aurait plus <see cref="MinMapHeight"/>, par exemple filtres ouverts.
/// </summary>
public static class SearchMapLayout
{
    /// <summary>Hauteur minimale de la carte, en unités indépendantes de la densité.</summary>
    public const double MinMapHeight = 240;

    /// <summary>Hauteur à donner au panneau, ou <c>null</c> tant que les tailles ne sont pas encore mesurées.</summary>
    /// <param name="panelHeight">Hauteur naturelle du panneau.</param>
    /// <param name="availableHeight">Hauteur disponible pour le panneau et la carte.</param>
    /// <remarks>Sur un écran trop bas pour la hauteur minimale de la carte (paysage), le panneau et la carte se partagent la hauteur.</remarks>
    public static double? PanelHeight(double panelHeight, double availableHeight) =>
        panelHeight <= 0 || availableHeight <= 0
            ? null
            : Math.Min(panelHeight, Math.Max(availableHeight - MinMapHeight, availableHeight / 2));
}
