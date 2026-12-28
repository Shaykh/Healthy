namespace Healthy.Notification.Application.Sms;

/// <summary>Causes fermées d'un remboursement (<c>payment.refunded</c>, catalogue, itération 17).</summary>
public static class RefundCauses
{
    /// <summary>Annulation du rendez-vous.</summary>
    public const string Cancellation = "cancellation";

    /// <summary>Paiement abouti qui n'a pas pu être appliqué.</summary>
    public const string UnappliedPayment = "unapplied_payment";

    /// <summary>Remboursement manuel.</summary>
    public const string Manual = "manual";
}
