using Healthy.Payment.Application.DTOs;
using Healthy.Payment.Application.Ports;
using Healthy.Payment.Domain;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Payment;

namespace Healthy.Payment.Application.Commands.ViewPlatformPayment;

/// <summary>Détail lu par les vues (sans nom, ni motif, ni <c>redirectUrl</c>) et consultation journalisée (<c>view-payment</c>, D15).</summary>
public sealed class ViewPlatformPaymentCommandHandler(
    ISupervisionReader reader,
    ICurrentUser user,
    IOutboxWriter outbox,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<ViewPlatformPaymentCommand, Result<PlatformPaymentDetailResponse>>
{
    public async Task<Result<PlatformPaymentDetailResponse>> HandleAsync(ViewPlatformPaymentCommand command, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var payment = await reader.GetAsync(command.PaymentId, now, cancellationToken);
        if (payment is null)
            return Result.Failure<PlatformPaymentDetailResponse>(PaymentErrors.NotFound());

        var transitions = await reader.ListTransitionsAsync(command.PaymentId, cancellationToken);
        await outbox.EnqueueAsync("payment.admin-action-recorded", new PaymentAdminActionRecordedIntegrationEvent
        {
            ActorId = user.Subject ?? string.Empty,
            ActorRoles = user.PlatformRoles.Order(StringComparer.Ordinal).ToList(),
            Action = "view-payment",
            SubjectKind = "payment",
            SubjectId = payment.Id.ToString(),
            OccurredAt = now
        }, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var s = payment.ToResponse();
        return Result.Success(new PlatformPaymentDetailResponse(
            s.Id, s.AppointmentId, s.AppointmentCode, s.PatientId, s.AmountXof, s.Channel, s.Status, s.FailureReason, s.PayerPhoneMasked, s.ProviderReference,
            s.CreatedAt, s.CompletedAt, s.RefundedAmountXof, s.Refunds, s.EstablishmentId, s.Provider, s.ProviderFeeXof, s.PlatformCommissionXof, s.Alerts,
            transitions.Select(t => new PaymentTransitionResponse(t.Kind.ToWire(), t.From?.ToWire(), t.To.ToWire(), t.Source.ToWire(), t.OccurredAt)).ToList()));
    }
}
