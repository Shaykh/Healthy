namespace Healthy.Payment.Domain;

/// <summary>Cadence du rattrapage (D7, RG-070) : toutes les 2 minutes pendant 30 minutes, puis toutes les heures pendant 24 heures ; ensuite la transaction reste ouverte et signalée.</summary>
public static class RetrySchedule
{
    public static readonly TimeSpan Fast = TimeSpan.FromMinutes(2);

    public static readonly TimeSpan FastWindow = TimeSpan.FromMinutes(30);

    public static readonly TimeSpan Slow = TimeSpan.FromHours(1);

    public static readonly TimeSpan SlowWindow = TimeSpan.FromHours(24);

    /// <summary>Âge minimal d'une transaction pour qu'une référence inconnue de l'agrégateur l'échoue (<c>provider_error</c>).</summary>
    public static readonly TimeSpan UnknownReferenceGrace = TimeSpan.FromMinutes(2);

    /// <summary>Âge au-delà duquel une transaction ouverte est signalée en supervision.</summary>
    public static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(30);

    /// <summary>Délai laissé au rendez-vous pour confirmer un paiement réussi avant de le signaler comme non appliqué.</summary>
    public static readonly TimeSpan SuccessNotAppliedAfter = TimeSpan.FromMinutes(15);

    /// <summary>Âge au-delà duquel un remboursement ni abouti ni échoué est signalé en supervision.</summary>
    public static readonly TimeSpan RefundStaleAfter = TimeSpan.FromHours(24);

    public static DateTime? NextCheck(DateTime createdAt, DateTime now)
    {
        var age = now - createdAt;
        if (age < FastWindow)
            return now + Fast;
        return age < FastWindow + SlowWindow ? now + Slow : null;
    }
}
