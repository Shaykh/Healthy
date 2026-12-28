namespace Healthy.Shared.IntegrationEvents.Appointment;

/// <summary>
/// Publié (<c>appointment.payment-unapplied</c>) quand un paiement réussi ne peut pas être appliqué au rendez-vous (itération 17, D9) : Payment le rembourse intégralement.
/// </summary>
[EventClassification(DataClassification.Internal)]
public sealed record AppointmentPaymentUnappliedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du rendez-vous.</summary>
    public Guid AppointmentId { get; init; }
    /// <summary>Identifiant de la transaction.</summary>
    public Guid PaymentId { get; init; }
    /// <summary>Cause fermée : <c>slot_unavailable</c>, <c>appointment_cancelled</c> ou <c>appointment_past</c>.</summary>
    public string ReasonCode { get; init; } = string.Empty;
}
