using Healthy.Payment.Application.DTOs;
using Healthy.Payment.Application.Ports;
using Healthy.Payment.Application.Services;
using Healthy.Payment.Domain;
using Healthy.Payment.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Payment.Application.Commands.RefundPayment;

/// <summary>Plafond du cumul vérifié sous verrou ; le rendez-vous n'est pas annulé (D11).</summary>
public sealed class RefundPaymentCommandHandler(
    IAccessGuard guard,
    IPaymentRepository payments,
    IRefundRepository refunds,
    IPaymentTransactionRunner runner,
    IEstablishmentContextAccessor context,
    TimeProvider clock) : ICommandHandler<RefundPaymentCommand, Result<RefundResponse>>
{
    public async Task<Result<RefundResponse>> HandleAsync(RefundPaymentCommand command, CancellationToken cancellationToken)
    {
        var reason = command.Reason?.Trim();
        if (command.AmountXof is not >= 1)
            return Fail(PaymentErrors.InvalidRefund("The amount must be at least 1."));
        if (string.IsNullOrEmpty(reason) || reason.Length > Refund.MaxReasonLength)
            return Fail(PaymentErrors.InvalidRefund("The reason is required and limited to 500 characters."));

        var found = await payments.GetAsync(command.PaymentId, cancellationToken);
        if (found is null || guard.IsActiveEstablishment(found.EstablishmentId).IsFailure)
            return Fail(PaymentErrors.NotFound());

        using var scope = context.Use(found.EstablishmentId);
        return await runner.RunAsync(found.AppointmentId, async ct =>
        {
            var payment = await payments.GetAsync(command.PaymentId, ct);
            if (payment is null)
                return Fail(PaymentErrors.NotFound());
            if (!payment.WasCollected || payment.RefundedAmountXof >= payment.AmountXof)
                return Fail(PaymentErrors.NotRefundable());

            var existing = await refunds.ListByPaymentsAsync([payment.Id], ct);
            if (command.AmountXof.Value > RefundPolicy.Remaining(payment, existing))
                return Fail(PaymentErrors.RefundExceedsBalance());

            var refund = Refund.Request(payment, command.AmountXof.Value, RefundCause.Manual, reason, clock.GetUtcNow().UtcDateTime);
            refunds.Add(refund);
            return Result.Success(refund.ToResponse(PaymentAudience.Establishment));
        }, cancellationToken);
    }

    private static Result<RefundResponse> Fail(Error error) => Result.Failure<RefundResponse>(error);
}
