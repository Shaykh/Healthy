using Healthy.Shared.Domain.Common;

namespace Healthy.Payment.Domain;

/// <summary>
/// Remboursement d'un paiement (D10, D11) : <c>requested</c>, <c>pending</c> chez l'agrégateur, puis <c>succeeded</c> ou <c>failed</c> après trois essais. Un remboursement
/// <c>failed</c> libère son montant. Au plus un remboursement automatique par paiement (index unique partiel).
/// </summary>
public sealed class Refund : IEstablishmentScoped, IPatientScoped
{
    public const int MaxAttempts = 3;

    public const int MaxReasonLength = 500;

    private Refund()
    {
    }

    public Guid Id { get; private set; }

    public Guid PaymentId { get; private set; }

    public Guid EstablishmentId { get; private set; }

    public Guid PatientId { get; private set; }

    public int AmountXof { get; private set; }

    public RefundStatus Status { get; private set; }

    public RefundCause Cause { get; private set; }

    /// <summary>Motif saisi d'un remboursement manuel : jamais publié ni journalisé (D11).</summary>
    public string? Reason { get; private set; }

    /// <summary>Nombre d'échecs définitifs rendus par l'agrégateur.</summary>
    public int Attempts { get; private set; }

    public string? ProviderReference { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime? CompletedAt { get; private set; }

    public DateTime? NextAttemptAt { get; private set; }

    public bool IsAutomatic => Cause != RefundCause.Manual;

    public bool IsOpen => Status is RefundStatus.Requested or RefundStatus.Pending;

    /// <summary>Référence idempotente côté agrégateur, propre à l'essai en cours.</summary>
    public string MerchantReference => $"{Id:N}-{Attempts + 1}";

    public static Refund Request(PaymentTransaction payment, int amountXof, RefundCause cause, string? reason, DateTime now)
    {
        if (amountXof <= 0)
            throw new ArgumentOutOfRangeException(nameof(amountXof));
        return new Refund
        {
            Id = Guid.NewGuid(),
            PaymentId = payment.Id,
            EstablishmentId = payment.EstablishmentId,
            PatientId = payment.PatientId,
            AmountXof = amountXof,
            Status = RefundStatus.Requested,
            Cause = cause,
            Reason = cause == RefundCause.Manual ? reason : null,
            CreatedAt = now,
            NextAttemptAt = now
        };
    }

    public void Submitted(string providerReference, DateTime nextCheck)
    {
        Require(RefundStatus.Requested);
        ProviderReference = providerReference;
        Status = RefundStatus.Pending;
        NextAttemptAt = nextCheck;
    }

    public void Postpone(DateTime nextAttempt)
    {
        if (!IsOpen)
            throw new InvalidOperationException($"A refund in status {Status} cannot be postponed.");
        NextAttemptAt = nextAttempt;
    }

    public void Succeed(DateTime now)
    {
        Require(RefundStatus.Pending);
        Status = RefundStatus.Succeeded;
        CompletedAt = now;
        NextAttemptAt = null;
    }

    /// <summary>Échec définitif d'un essai : nouvel essai jusqu'au troisième, puis <c>failed</c>.</summary>
    public void AttemptFailed(DateTime now, DateTime retryAt)
    {
        if (!IsOpen)
            throw new InvalidOperationException($"A refund in status {Status} cannot fail.");
        Attempts++;
        ProviderReference = null;
        if (Attempts >= MaxAttempts)
        {
            Status = RefundStatus.Failed;
            CompletedAt = now;
            NextAttemptAt = null;
            return;
        }

        Status = RefundStatus.Requested;
        NextAttemptAt = retryAt;
    }

    private void Require(RefundStatus expected)
    {
        if (Status != expected)
            throw new InvalidOperationException($"The refund is {Status}, expected {expected}.");
    }
}
