namespace Healthy.Shared.IntegrationEvents.Payment;

/// <summary>
/// Publié (<c>payment.failed</c>) à l'échec d'un paiement (itération 17).
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record PaymentFailedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant de la transaction.</summary>
    public Guid PaymentId { get; init; }
    /// <summary>Identifiant du rendez-vous.</summary>
    public Guid AppointmentId { get; init; }
    /// <summary>Code court du rendez-vous.</summary>
    public string Code { get; init; } = string.Empty;
    /// <summary>Patient concerné (la personne à charge pour un proche).</summary>
    public Guid PatientId { get; init; }
    /// <summary>Patient qui a réservé : destinataire des messages (RG-039).</summary>
    public Guid BookedByPatientId { get; init; }
    /// <summary>Cause fermée : <c>declined</c>, <c>insufficient_funds</c>, <c>cancelled_by_payer</c>, <c>timeout</c> ou <c>provider_error</c>.</summary>
    public string ReasonCode { get; init; } = string.Empty;
}
