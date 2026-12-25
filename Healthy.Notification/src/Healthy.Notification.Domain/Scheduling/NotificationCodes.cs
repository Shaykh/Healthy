namespace Healthy.Notification.Domain.Scheduling;

/// <summary>Natures des envois planifiés (DAT § 7, <c>scheduled_notifications.kind</c>).</summary>
public static class NotificationKinds
{
    public const string Confirmation = "confirmation";
    public const string Reminder = "reminder";
    public const string Cancellation = "cancellation";
    public const string Rescheduling = "rescheduling";
    public const string WaitlistOffer = "waitlist_offer";

    /// <summary>Valeur de <c>Notification.kind</c> du contrat pour une nature d'envoi.</summary>
    public static string ToApplicationKind(string kind) => kind switch
    {
        Confirmation => "appointment_confirmed",
        Reminder => "appointment_reminder",
        Cancellation => "appointment_cancelled",
        Rescheduling => "appointment_rescheduled",
        WaitlistOffer => "waitlist_offer",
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
