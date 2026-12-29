namespace Healthy.Appointment.Application.Booking;

/// <summary>Réglages de la réservation en ligne (section de configuration <c>Booking</c>, itération 17).</summary>
public sealed class BookingOptions
{
    /// <summary>Section de configuration.</summary>
    public const string SectionName = "Booking";

    /// <summary>
    /// Interrupteur du paiement en ligne (D6), <b>désactivé par défaut</b> et en Production tant qu'aucun agrégateur réel n'est branché. Désactivé, la réservation est celle de l'itération 16 ;
    /// l'expiration et le résultat d'un paiement déjà demandé restent traités.
    /// </summary>
    public bool OnlinePaymentEnabled { get; set; }

    /// <summary>Durée de la retenue du créneau en minutes (D4), bornée au début du rendez-vous.</summary>
    public int PaymentHoldMinutes { get; set; } = 15;
}
