namespace Healthy.Payment.Domain;

/// <summary>Statut d'une transaction (spécifications paiement § 3). Un remboursement partiel laisse <see cref="Succeeded"/> (A2).</summary>
public enum PaymentStatus
{
    /// <summary>Demande enregistrée, pas encore acceptée par l'agrégateur.</summary>
    Initiated,

    /// <summary>Demande acceptée par l'agrégateur, résultat attendu.</summary>
    Pending,

    /// <summary>Paiement vérifié auprès de l'agrégateur (RG-061).</summary>
    Succeeded,

    /// <summary>Échec ; un succès tardif ne change pas ce statut (A1).</summary>
    Failed,

    /// <summary>Remboursement total abouti (A2).</summary>
    Refunded
}

/// <summary>Canal de paiement.</summary>
public enum PaymentChannel
{
    Orange,
    Mtn,
    Moov,
    Wave,
    Card
}

/// <summary>Cause fermée d'un échec, sans texte du prestataire.</summary>
public enum PaymentFailureReason
{
    Declined,
    InsufficientFunds,
    CancelledByPayer,
    Timeout,
    ProviderError
}

/// <summary>Source d'une transition (RG-069).</summary>
public enum TransitionSource
{
    /// <summary>Demande du patient.</summary>
    Request,

    /// <summary>Notification signée puis vérification serveur.</summary>
    Webhook,

    /// <summary>Rattrapage.</summary>
    Polling,

    /// <summary>Remboursement manuel.</summary>
    BackOffice,

    /// <summary>Remboursement automatique.</summary>
    Event
}

/// <summary>Nature d'une entrée du journal.</summary>
public enum PaymentEventKind
{
    Transition,
    LateSuccess
}

/// <summary>Statut d'un remboursement (D11).</summary>
public enum RefundStatus
{
    Requested,
    Pending,
    Succeeded,
    Failed
}

/// <summary>Origine fermée d'un remboursement (A4).</summary>
public enum RefundCause
{
    Cancellation,
    UnappliedPayment,
    Manual
}

/// <summary>Valeurs du contrat (et de la base) des énumérations du paiement.</summary>
public static class Wire
{
    private static readonly (PaymentStatus Value, string Text)[] Statuses =
    [
        (PaymentStatus.Initiated, "initiated"), (PaymentStatus.Pending, "pending"), (PaymentStatus.Succeeded, "succeeded"),
        (PaymentStatus.Failed, "failed"), (PaymentStatus.Refunded, "refunded")
    ];

    private static readonly (PaymentChannel Value, string Text)[] Channels =
    [
        (PaymentChannel.Orange, "orange"), (PaymentChannel.Mtn, "mtn"), (PaymentChannel.Moov, "moov"), (PaymentChannel.Wave, "wave"), (PaymentChannel.Card, "card")
    ];

    private static readonly (PaymentFailureReason Value, string Text)[] Reasons =
    [
        (PaymentFailureReason.Declined, "declined"), (PaymentFailureReason.InsufficientFunds, "insufficient_funds"),
        (PaymentFailureReason.CancelledByPayer, "cancelled_by_payer"), (PaymentFailureReason.Timeout, "timeout"), (PaymentFailureReason.ProviderError, "provider_error")
    ];

    public static string ToWire(this PaymentStatus value) => Statuses.First(s => s.Value == value).Text;

    public static string ToWire(this PaymentChannel value) => Channels.First(s => s.Value == value).Text;

    public static string ToWire(this PaymentFailureReason value) => Reasons.First(s => s.Value == value).Text;

    public static string ToWire(this TransitionSource value) => value switch
    {
        TransitionSource.Request => "request",
        TransitionSource.Webhook => "webhook",
        TransitionSource.Polling => "polling",
        TransitionSource.BackOffice => "back_office",
        _ => "event"
    };

    public static string ToWire(this PaymentEventKind value) => value == PaymentEventKind.LateSuccess ? "late_success" : "transition";

    public static string ToWire(this RefundStatus value) => value.ToString().ToLowerInvariant();

    public static string ToWire(this RefundCause value) => value switch
    {
        RefundCause.Cancellation => "cancellation",
        RefundCause.UnappliedPayment => "unapplied_payment",
        _ => "manual"
    };

    public static bool TryParseStatus(string? text, out PaymentStatus value) => TryParse(Statuses, text, out value);

    public static bool TryParseChannel(string? text, out PaymentChannel value) => TryParse(Channels, text, out value);

    public static PaymentStatus ParseStatus(string text) => Statuses.First(s => s.Text == text).Value;

    public static PaymentChannel ParseChannel(string text) => Channels.First(s => s.Text == text).Value;

    public static PaymentFailureReason ParseReason(string text) => Reasons.First(s => s.Text == text).Value;

    public static TransitionSource ParseSource(string text) => Enum.GetValues<TransitionSource>().First(s => s.ToWire() == text);

    public static PaymentEventKind ParseKind(string text) => text == "late_success" ? PaymentEventKind.LateSuccess : PaymentEventKind.Transition;

    public static RefundStatus ParseRefundStatus(string text) => Enum.GetValues<RefundStatus>().First(s => s.ToWire() == text);

    public static RefundCause ParseCause(string text) => Enum.GetValues<RefundCause>().First(s => s.ToWire() == text);

    private static bool TryParse<T>((T Value, string Text)[] map, string? text, out T value)
        where T : struct
    {
        foreach (var entry in map)
        {
            if (string.Equals(entry.Text, text, StringComparison.Ordinal))
            {
                value = entry.Value;
                return true;
            }
        }

        value = default;
        return false;
    }
}
