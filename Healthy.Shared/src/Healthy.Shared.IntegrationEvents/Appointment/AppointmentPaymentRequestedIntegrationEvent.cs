namespace Healthy.Shared.IntegrationEvents.Appointment;

/// <summary>
/// Publié (<c>appointment.payment-requested</c>) à la réservation en ligne : le créneau est retenu et le paiement attendu (itération 17, D3, D4). Consommé par Payment (projection <c>PayableAppointments</c>).
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record AppointmentPaymentRequestedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du rendez-vous.</summary>
    public Guid AppointmentId { get; init; }
    /// <summary>Code court du rendez-vous.</summary>
    public string Code { get; init; } = string.Empty;
    /// <summary>Patient concerné (la personne à charge pour un proche).</summary>
    public Guid PatientId { get; init; }
    /// <summary>Patient qui a réservé : destinataire des messages (RG-039).</summary>
    public Guid BookedByPatientId { get; init; }
    /// <summary>Montant à payer en ligne, figé à la réservation (francs CFA, D5) ; pas le tarif.</summary>
    public int AmountXof { get; init; }
    /// <summary>Échéance (UTC) de la retenue du créneau.</summary>
    public DateTime ExpiresAt { get; init; }
}
