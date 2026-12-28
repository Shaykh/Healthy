using Healthy.Appointment.Domain.Events;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

/// <summary>Écrit <c>appointment.payment-requested</c> par l'outbox (identifiants, montant figé et échéance seulement).</summary>
public sealed class AppointmentPaymentRequestedEventHandler(IOutboxWriter outbox, ILogger<AppointmentPaymentRequestedEventHandler> logger) : IDomainEventHandler<AppointmentPaymentRequestedEvent>
{
    /// <summary>Clé de routage.</summary>
    public const string RoutingKey = "appointment.payment-requested";

    public async Task HandleAsync(AppointmentPaymentRequestedEvent domainEvent, CancellationToken cancellationToken)
    {
        logger.LogInformation("Payment requested for appointment {AppointmentId}", domainEvent.AppointmentId);
        await outbox.EnqueueAsync(
            RoutingKey,
            new AppointmentPaymentRequestedIntegrationEvent
            {
                AppointmentId = domainEvent.AppointmentId,
                Code = domainEvent.Code,
                PatientId = domainEvent.PatientId,
                BookedByPatientId = domainEvent.BookedByPatientId,
                AmountXof = domainEvent.AmountXof,
                ExpiresAt = domainEvent.ExpiresAt,
                EstablishmentId = domainEvent.EstablishmentId,
                OccurredOn = domainEvent.OccurredOn
            },
            cancellationToken);
    }
}
