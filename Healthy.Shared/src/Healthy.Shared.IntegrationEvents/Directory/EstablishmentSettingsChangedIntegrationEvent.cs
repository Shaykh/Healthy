namespace Healthy.Shared.IntegrationEvents.Directory;

/// <summary>Valeurs effectives des paramètres d'un établissement, portées par <see cref="EstablishmentSettingsChangedIntegrationEvent"/>.</summary>
public sealed record EstablishmentSettingsPayload
{
    /// <summary>Horizon de réservation (jours).</summary>
    public int BookingHorizonDays { get; init; }
    /// <summary>Délai minimal avant un rendez-vous (heures).</summary>
    public int MinimumNoticeHours { get; init; }
    /// <summary>Délai d'annulation gratuite (heures).</summary>
    public int FreeCancellationHours { get; init; }
    /// <summary>Paiement sur place autorisé.</summary>
    public bool OnSitePaymentAllowed { get; init; }
    /// <summary>Acompte en ligne (pourcentage du tarif).</summary>
    public int DepositPercent { get; init; }
    /// <summary>Rappels (<c>PT&lt;n&gt;H</c> ou <c>PT&lt;n&gt;M</c> avant le rendez-vous, ou <c>D-1@HH:MM</c> la veille, à l'heure locale de l'établissement).</summary>
    public IReadOnlyList<string> Reminders { get; init; } = [];
}

/// <summary>
/// Publié (<c>directory.establishment-settings-changed</c>) à chaque version des paramètres d'un établissement (D11). Consommé par Appointment (horizon,
/// délais) et Payment (acompte) aux itérations suivantes ; l'application aux seuls rendez-vous futurs (RG-083) relève du consommateur.
/// L'établissement est celui de l'enveloppe.
/// </summary>
[EventClassification(DataClassification.Internal)]
public sealed record EstablishmentSettingsChangedIntegrationEvent : IntegrationEvent
{
    /// <summary>Valeurs effectives.</summary>
    public EstablishmentSettingsPayload Settings { get; init; } = new();
    /// <summary>Numéro de la version.</summary>
    public int Version { get; init; }
    /// <summary>Instant d'enregistrement de la version (UTC).</summary>
    public DateTime EffectiveFrom { get; init; }
}
