using System.Text.Json;
using Healthy.Shared.Application.Common;
using Healthy.Appointment.Domain.Events;
using Healthy.Shared.IntegrationEvents.Appointment;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

public sealed class AppointmentNoShowEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<AppointmentNoShowEventHandler> logger)
    : INotificationHandler<DomainEventNotification<AppointmentNoShowEvent>>
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task Handle(DomainEventNotification<AppointmentNoShowEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        logger.LogInformation("Appointment marked as no-show: AppointmentId={AppointmentId}", domainEvent.AppointmentId);

        var integrationEvent = new AppointmentNoShowIntegrationEvent
        {
            AppointmentId = domainEvent.AppointmentId,
            PatientId = domainEvent.PatientId,
            OccurredOn = domainEvent.OccurredOn
        };

        var payloadJson = JsonSerializer.Serialize(integrationEvent, JsonOptions);
        await outboxWriter.EnqueueAsync(
            "healthy.exchange",
            "appointment.noshow",
            typeof(AppointmentNoShowIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
