using System.Text.Json;
using Healthy.Shared.Application.Common;
using Healthy.Appointment.Domain.Events;
using Healthy.Shared.IntegrationEvents.Appointment;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

public sealed class AppointmentRescheduledEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<AppointmentRescheduledEventHandler> logger)
    : INotificationHandler<DomainEventNotification<AppointmentRescheduledEvent>>
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task Handle(DomainEventNotification<AppointmentRescheduledEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        logger.LogInformation("Appointment rescheduled: AppointmentId={AppointmentId}, OldStartTime={OldStartTime}, NewStartTime={NewStartTime}",
            domainEvent.AppointmentId, domainEvent.OldAppointmentTime.StartTime, domainEvent.NewAppointmentTime.StartTime);

        var integrationEvent = new AppointmentRescheduledIntegrationEvent
        {
            AppointmentId = domainEvent.AppointmentId,
            PatientId = domainEvent.PatientId,
            OldStartTime = domainEvent.OldAppointmentTime.StartTime,
            OldEndTime = domainEvent.OldAppointmentTime.EndTime,
            NewStartTime = domainEvent.NewAppointmentTime.StartTime,
            NewEndTime = domainEvent.NewAppointmentTime.EndTime,
            OccurredOn = domainEvent.OccurredOn
        };

        var payloadJson = JsonSerializer.Serialize(integrationEvent, JsonOptions);
        await outboxWriter.EnqueueAsync(
            "healthy.exchange",
            "appointment.rescheduled",
            typeof(AppointmentRescheduledIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
