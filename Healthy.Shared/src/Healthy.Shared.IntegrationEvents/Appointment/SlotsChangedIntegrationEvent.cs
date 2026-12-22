namespace Healthy.Shared.IntegrationEvents.Appointment;

/// <summary>
/// Publié (<c>appointment.slots-changed</c>) quand la prochaine disponibilité d'un professionnel sur un site change. Le consommateur de Directory
/// (colonne <c>next_available_at</c> de <c>search_entries</c>) est livré à l'itération 14 ; le producteur est Appointment depuis l'itération 15 (D8 : recalcul par site, outbox, seulement au changement de valeur). Classé <c>public</c> : seuls
/// des identifiants et une date, aucune donnée de patient (exception à la classification par défaut du domaine Appointment).
/// </summary>
[EventClassification(DataClassification.Public)]
public sealed record SlotsChangedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du professionnel.</summary>
    public Guid ProfessionalId { get; init; }
    /// <summary>Identifiant du site.</summary>
    public Guid SiteId { get; init; }
    /// <summary>Prochaine disponibilité ; <see langword="null"/> quand plus aucune disponibilité n'est ouverte.</summary>
    public DateTime? NextAvailableAt { get; init; }
}
