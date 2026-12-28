namespace Healthy.Shared.IntegrationEvents.Payment;

/// <summary>
/// Publié (<c>payment.succeeded</c>) après vérification serveur d'un paiement réussi (itération 17, D7, RG-061). Aucun numéro payeur.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record PaymentSucceededIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant de la transaction.</summary>
    public Guid PaymentId { get; init; }
    /// <summary>Identifiant du rendez-vous.</summary>
    public Guid AppointmentId { get; init; }
    /// <summary>Patient concerné (la personne à charge pour un proche).</summary>
    public Guid PatientId { get; init; }
    /// <summary>Patient qui a réservé : destinataire des messages (RG-039).</summary>
    public Guid BookedByPatientId { get; init; }
    /// <summary>Montant encaissé (francs CFA).</summary>
    public int AmountXof { get; init; }
    /// <summary>Canal : <c>orange</c>, <c>mtn</c>, <c>moov</c>, <c>wave</c> ou <c>card</c>.</summary>
    public string Channel { get; init; } = string.Empty;
    /// <summary>Référence de l'agrégateur, jamais journalisée.</summary>
    public string ProviderReference { get; init; } = string.Empty;
    /// <summary>Instant (UTC) de la réussite.</summary>
    public DateTime SucceededAt { get; init; }
}
