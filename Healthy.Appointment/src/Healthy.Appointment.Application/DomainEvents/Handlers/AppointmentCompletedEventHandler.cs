using System.Text.Json;
using Healthy.Shared.Application.Common;
using Healthy.Appointment.Domain.Events;
using Healthy.Shared.IntegrationEvents.Appointment;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

public sealed class AppointmentCompletedEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<AppointmentCompletedEventHandler> logger)
    : INotificationHandler<DomainEventNotification<AppointmentCompletedEvent>>
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task Handle(DomainEventNotification<AppointmentCompletedEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        logger.LogInformation("Appointment completed: AppointmentId={AppointmentId}, PatientId={PatientId}", domainEvent.AppointmentId, domainEvent.PatientId);

        var integrationEvent = new AppointmentCompletedIntegrationEvent
        {
            AppointmentId = domainEvent.AppointmentId,
            PatientId = domainEvent.PatientId,
            OccurredOn = domainEvent.OccurredOn
        };

        var payloadJson = JsonSerializer.Serialize(integrationEvent, JsonOptions);
        await outboxWriter.EnqueueAsync(
            "healthy.exchange",
            "appointment.completed",
            typeof(AppointmentCompletedIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
