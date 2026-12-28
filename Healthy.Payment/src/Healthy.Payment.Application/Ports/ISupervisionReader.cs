using Healthy.Payment.Domain;

namespace Healthy.Payment.Application.Ports;

public enum PaymentAlert
{
    PendingTooLong,
    RefundFailed,
    SuccessNotApplied,

    /// <summary>Remboursement ni abouti ni échoué 24 heures après sa création.</summary>
    RefundPendingTooLong
}

public sealed record SupervisionFilter(
    PaymentStatus? Status, int? OlderThanMinutes, PaymentAlert? Alert, Guid? EstablishmentId, DateTime? From, DateTime? To);

/// <summary>Paiement lu par les vues de supervision : sans nom, sans <c>redirectUrl</c>.</summary>
public sealed record SupervisedPayment(
    Guid Id, Guid AppointmentId, string AppointmentCode, Guid EstablishmentId, Guid PatientId, int AmountXof, PaymentChannel Channel, PaymentStatus Status,
    PaymentFailureReason? FailureReason, string? PayerPhoneMasked, string Provider, string? ProviderReference, int ProviderFeeXof, int PlatformCommissionXof,
    int RefundedAmountXof, DateTime CreatedAt, DateTime? CompletedAt, IReadOnlyList<SupervisedRefund> Refunds, IReadOnlyList<PaymentAlert> Alerts);

/// <summary>Remboursement vu par la supervision : <b>sans motif</b> (la vue ne l'expose pas).</summary>
public sealed record SupervisedRefund(Guid Id, Guid PaymentId, int AmountXof, RefundStatus Status, RefundCause Cause, DateTime CreatedAt, DateTime? CompletedAt);

public sealed record SupervisedTransition(PaymentEventKind Kind, PaymentStatus? From, PaymentStatus To, TransitionSource Source, DateTime OccurredAt);

/// <summary>Lecture de la plateforme par les vues en lecture seule du rôle <c>healthy_payment_system</c> (D15).</summary>
public interface ISupervisionReader
{
    Task<(IReadOnlyList<SupervisedPayment> Items, int Total)> ListAsync(SupervisionFilter filter, DateTime now, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<SupervisedPayment?> GetAsync(Guid paymentId, DateTime now, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SupervisedTransition>> ListTransitionsAsync(Guid paymentId, CancellationToken cancellationToken = default);
}
