using Healthy.Appointment.Domain.Events;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

/// <summary>Écrit <c>appointment.payment-unapplied</c> par l'outbox : Payment rembourse intégralement (D9).</summary>
public sealed class AppointmentPaymentUnappliedEventHandler(IOutboxWriter outbox, ILogger<AppointmentPaymentUnappliedEventHandler> logger) : IDomainEventHandler<AppointmentPaymentUnappliedEvent>
{
    /// <summary>Clé de routage.</summary>
    public const string RoutingKey = "appointment.payment-unapplied";

    public async Task HandleAsync(AppointmentPaymentUnappliedEvent domainEvent, CancellationToken cancellationToken)
    {
        logger.LogWarning("Payment {PaymentId} could not be applied to appointment {AppointmentId}: {ReasonCode}", domainEvent.PaymentId, domainEvent.AppointmentId, domainEvent.ReasonCode);
        await outbox.EnqueueAsync(
            RoutingKey,
            new AppointmentPaymentUnappliedIntegrationEvent
            {
                AppointmentId = domainEvent.AppointmentId,
                PaymentId = domainEvent.PaymentId,
                ReasonCode = domainEvent.ReasonCode,
                EstablishmentId = domainEvent.EstablishmentId,
                OccurredOn = domainEvent.OccurredOn
            },
            cancellationToken);
    }
}
