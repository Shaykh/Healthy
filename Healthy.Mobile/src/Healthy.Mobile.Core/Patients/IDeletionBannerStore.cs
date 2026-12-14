namespace Healthy.Mobile.Core.Patients;

/// <summary>
/// Mémoire locale de la dernière date d'annulation de suppression déjà montrée (RG-007, D10) : le bandeau « suppression annulée »
/// n'est affiché qu'une fois par date. Implémentée par l'application (préférences).
/// </summary>
public interface IDeletionBannerStore
{
    /// <summary>Dernière date d'annulation montrée, ou <see langword="null"/> si aucune.</summary>
    DateTimeOffset? LastShownCancelledAt { get; }

    /// <summary>Mémorise la date d'annulation qui vient d'être montrée.</summary>
    void MarkShown(DateTimeOffset cancelledAt);
}
