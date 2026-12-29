using Healthy.Appointment.Domain.Events;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

/// <summary>Écrit <c>appointment.expired</c> par l'outbox (identifiants seulement).</summary>
public sealed class AppointmentExpiredEventHandler(IOutboxWriter outbox, ILogger<AppointmentExpiredEventHandler> logger) : IDomainEventHandler<AppointmentExpiredEvent>
{
    /// <summary>Clé de routage.</summary>
    public const string RoutingKey = "appointment.expired";

    public async Task HandleAsync(AppointmentExpiredEvent domainEvent, CancellationToken cancellationToken)
    {
        logger.LogInformation("Appointment expired without payment: AppointmentId={AppointmentId}", domainEvent.AppointmentId);
        await outbox.EnqueueAsync(
            RoutingKey,
            new AppointmentExpiredIntegrationEvent
            {
                AppointmentId = domainEvent.AppointmentId,
                Code = domainEvent.Code,
                PatientId = domainEvent.PatientId,
                BookedByPatientId = domainEvent.BookedByPatientId,
                EstablishmentId = domainEvent.EstablishmentId,
                OccurredOn = domainEvent.OccurredOn
            },
            cancellationToken);
    }
}
