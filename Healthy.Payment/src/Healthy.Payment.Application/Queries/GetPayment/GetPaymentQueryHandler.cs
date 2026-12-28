using Healthy.Payment.Application.DTOs;
using Healthy.Payment.Domain;
using Healthy.Payment.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Payment.Application.Queries.GetPayment;

/// <summary>
/// Selon l'appelant (arbitrage 5) : avec l'établissement du paiement actif (<c>X-Establishment-Id</c>) et un rôle de facturation, la vue de l'établissement (motifs, sans
/// <c>redirectUrl</c>) ; sinon le patient ou son responsable (<c>redirectUrl</c> si ouverte, sans motif) ; sinon <c>404</c>.
/// </summary>
public sealed class GetPaymentQueryHandler(ICurrentUser user, IAccessGuard guard, IPaymentRepository payments, IRefundRepository refunds)
    : IQueryHandler<GetPaymentQuery, Result<PaymentResponse>>
{
    public async Task<Result<PaymentResponse>> HandleAsync(GetPaymentQuery query, CancellationToken cancellationToken)
    {
        var payment = await payments.GetAsync(query.PaymentId, cancellationToken);
        if (payment is null)
            return Result.Failure<PaymentResponse>(PaymentErrors.NotFound());

        PaymentAudience? audience = null;
        if (guard.IsActiveEstablishment(payment.EstablishmentId).IsSuccess && PaymentRoles.CanManage(user))
            audience = PaymentAudience.Establishment;
        else if (user.PatientId is not null && (await guard.IsSelfOrGuardianAsync(payment.PatientId, cancellationToken)).IsSuccess)
            audience = PaymentAudience.Patient;

        if (audience is null)
            return Result.Failure<PaymentResponse>(PaymentErrors.NotFound());

        var related = await refunds.ListByPaymentsAsync([payment.Id], cancellationToken);
        return Result.Success(payment.ToResponse(related, audience.Value));
    }
}
