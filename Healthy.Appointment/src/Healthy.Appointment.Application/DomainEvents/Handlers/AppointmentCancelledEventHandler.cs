using System.Text.Json;
using Healthy.Shared.Application.Common;
using Healthy.Appointment.Domain.Events;
using Healthy.Shared.IntegrationEvents.Appointment;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

public sealed class AppointmentCancelledEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<AppointmentCancelledEventHandler> logger)
    : INotificationHandler<DomainEventNotification<AppointmentCancelledEvent>>
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task Handle(DomainEventNotification<AppointmentCancelledEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        logger.LogInformation("Appointment cancelled: AppointmentId={AppointmentId}, PatientId={PatientId}, Reason={Reason}",
            domainEvent.AppointmentId, domainEvent.PatientId, domainEvent.Reason);

        var integrationEvent = new AppointmentCancelledIntegrationEvent
        {
            AppointmentId = domainEvent.AppointmentId,
            PatientId = domainEvent.PatientId,
            Reason = domainEvent.Reason,
            OccurredOn = domainEvent.OccurredOn
        };

        var payloadJson = JsonSerializer.Serialize(integrationEvent, JsonOptions);
        await outboxWriter.EnqueueAsync(
            "healthy.exchange",
            "appointment.cancelled",
            typeof(AppointmentCancelledIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
