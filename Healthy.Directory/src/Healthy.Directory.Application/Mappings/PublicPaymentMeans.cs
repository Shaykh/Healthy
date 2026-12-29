namespace Healthy.Directory.Application.Mappings;

/// <summary>Interrupteur du paiement en ligne (D6, itération 17) : même clé de configuration que dans Appointment, à régler de la même façon dans les deux services.</summary>
public sealed class OnlinePaymentOptions
{
    /// <summary>Section de configuration.</summary>
    public const string SectionName = "Booking";

    /// <summary>Le paiement en ligne est proposé ; faux par défaut.</summary>
    public bool OnlinePaymentEnabled { get; set; }
}

/// <summary>
/// Moyens de paiement annoncés par une fiche publique. Ils suivent la règle des conditions de réservation (D6) : <c>on_site</c> si l'établissement l'autorise,
/// <c>online</c> si le paiement en ligne est activé et qu'un acte payant se réserve en ligne, avec ou sans acompte.
/// </summary>
internal static class PublicPaymentMeans
{
    private const string OnSite = "on_site";
    private const string Online = "online";

    /// <param name="stored">Moyens de la projection ; seul <c>on_site</c> y est lu, <c>online</c> se décide à la lecture pour suivre l'interrupteur sans reconstruction.</param>
    /// <param name="onlineOffered">Paiement en ligne activé et au moins un acte concerné.</param>
    public static IReadOnlyList<string> Of(IEnumerable<string> stored, bool onlineOffered)
    {
        List<string> means = [];
        if (stored.Contains(OnSite, StringComparer.Ordinal))
            means.Add(OnSite);
        if (onlineOffered)
            means.Add(Online);
        return means;
    }
}
