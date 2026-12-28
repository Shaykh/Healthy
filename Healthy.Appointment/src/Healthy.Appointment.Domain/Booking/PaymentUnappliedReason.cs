namespace Healthy.Appointment.Domain.Booking;

/// <summary>Causes fermées de <c>appointment.payment-unapplied</c> (catalogue, D9).</summary>
public static class PaymentUnappliedReason
{
    /// <summary>Créneau pris ou plus réservable.</summary>
    public const string SlotUnavailable = "slot_unavailable";

    /// <summary>Rendez-vous annulé.</summary>
    public const string AppointmentCancelled = "appointment_cancelled";

    /// <summary>Rendez-vous commencé ou passé.</summary>
    public const string AppointmentPast = "appointment_past";
}
