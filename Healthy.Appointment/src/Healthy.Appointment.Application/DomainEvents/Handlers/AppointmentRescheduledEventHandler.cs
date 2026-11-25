using System.Text.Json;
using Healthy.Shared.Application.Cqrs;
using Healthy.Appointment.Domain.Events;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;
using IOutboxWriter = Healthy.Shared.Application.Common.IOutboxWriter;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

public sealed class AppointmentRescheduledEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<AppointmentRescheduledEventHandler> logger)
    : IDomainEventHandler<AppointmentRescheduledEvent>
{
    public async Task HandleAsync(AppointmentRescheduledEvent domainEvent, CancellationToken cancellationToken)
    {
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

        var payloadJson = JsonSerializer.Serialize(integrationEvent, IntegrationEventJson.Options);
        await outboxWriter.EnqueueAsync(
            "appointment.rescheduled",
            typeof(AppointmentRescheduledIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
