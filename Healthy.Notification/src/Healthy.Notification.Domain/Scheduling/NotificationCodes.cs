namespace Healthy.Notification.Domain.Scheduling;

/// <summary>Natures des envois planifiés (DAT § 7, <c>scheduled_notifications.kind</c>).</summary>
public static class NotificationKinds
{
    public const string Confirmation = "confirmation";
    public const string Reminder = "reminder";
    public const string Cancellation = "cancellation";
    public const string Rescheduling = "rescheduling";
    public const string WaitlistOffer = "waitlist_offer";

    /// <summary>Annulation par le patient d'un rendez-vous jamais confirmé : notification de l'application seule.</summary>
    public const string CancellationInApplicationOnly = "cancellation_app_only";

    /// <summary>Échec d'un paiement : notification de l'application seule.</summary>
    public const string PaymentFailed = "payment_failed";

    /// <summary>Retenue échue sans paiement : notification de l'application seule.</summary>
    public const string AppointmentExpired = "appointment_expired";

    /// <summary>Remboursement abouti à la suite d'une annulation.</summary>
    public const string RefundCancellation = "refund_cancellation";

    /// <summary>Remboursement d'un paiement qui n'a pas pu être appliqué (paiement tardif).</summary>
    public const string RefundUnappliedPayment = "refund_unapplied_payment";

    /// <summary>Remboursement décidé par l'établissement ou la plateforme.</summary>
    public const string RefundManual = "refund_manual";

    /// <summary>Indique que la nature ne produit qu'une notification de l'application, sans SMS (D12).</summary>
    public static bool IsInApplicationOnly(string kind) => kind is CancellationInApplicationOnly or PaymentFailed or AppointmentExpired;

    /// <summary>
    /// Indique qu'un envoi en attente de cette nature n'a plus lieu d'être après une annulation ou un déplacement. Les messages de paiement et de remboursement partent toujours.
    /// </summary>
    public static bool IsSupersededByAppointmentChange(string kind) => kind is Confirmation or Reminder or Rescheduling;

    /// <summary>Valeur de <c>Notification.kind</c> du contrat pour une nature d'envoi.</summary>
    public static string ToApplicationKind(string kind) => kind switch
    {
        Confirmation => "appointment_confirmed",
        Reminder => "appointment_reminder",
        Cancellation => "appointment_cancelled",
        Rescheduling => "appointment_rescheduled",
        WaitlistOffer => "waitlist_offer",
        CancellationInApplicationOnly => "appointment_cancelled",
        PaymentFailed => "payment_failed",
        AppointmentExpired => "appointment_expired",
        RefundCancellation or RefundUnappliedPayment or RefundManual => "payment_refunded",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown notification kind.")
    };
}

/// <summary>Statuts d'un envoi planifié.</summary>
public static class ScheduledStatus
{
    public const string Scheduled = "scheduled";
    public const string Sent = "sent";
    public const string Cancelled = "cancelled";
    public const string Failed = "failed";
}

/// <summary>Codes fermés d'échec d'envoi (<c>notification.delivery-failed</c>, catalogue § 4) : jamais le message du fournisseur.</summary>
public static class DeliveryFailureReasons
{
    public const string ProviderError = "provider_error";
    public const string InvalidRecipient = "invalid_recipient";
    public const string Timeout = "timeout";
    public const string Unknown = "unknown";
}
