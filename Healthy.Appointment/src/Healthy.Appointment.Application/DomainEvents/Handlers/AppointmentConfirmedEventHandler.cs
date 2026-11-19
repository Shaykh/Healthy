using System.Text.Json;
using Healthy.Shared.Application.Common;
using Healthy.Appointment.Domain.Events;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Appointment;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

public sealed class AppointmentConfirmedEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<AppointmentConfirmedEventHandler> logger)
    : INotificationHandler<DomainEventNotification<AppointmentConfirmedEvent>>
{
    public async Task Handle(DomainEventNotification<AppointmentConfirmedEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        logger.LogInformation("Appointment confirmed: AppointmentId={AppointmentId}", domainEvent.AppointmentId);

        var integrationEvent = new AppointmentConfirmedIntegrationEvent
        {
            AppointmentId = domainEvent.AppointmentId,
            PatientId = domainEvent.PatientId,
            OccurredOn = domainEvent.OccurredOn
        };

        var payloadJson = JsonSerializer.Serialize(integrationEvent, IntegrationEventJson.Options);
        await outboxWriter.EnqueueAsync(
            "appointment.confirmed",
            typeof(AppointmentConfirmedIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
