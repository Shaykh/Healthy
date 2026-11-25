using System.Text.Json;
using Healthy.Shared.Application.Cqrs;
using Healthy.Appointment.Domain.Events;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;
using IOutboxWriter = Healthy.Shared.Application.Common.IOutboxWriter;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

public sealed class AppointmentCreatedEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<AppointmentCreatedEventHandler> logger)
    : IDomainEventHandler<AppointmentCreatedEvent>
{
    public async Task HandleAsync(AppointmentCreatedEvent domainEvent, CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Appointment created: AppointmentId={AppointmentId}, PatientId={PatientId}, StaffId={StaffId}, StartTime={StartTime}",
            domainEvent.AppointmentId, domainEvent.PatientId.Value, domainEvent.StaffId.Value, domainEvent.AppointmentTime.StartTime);

        var integrationEvent = new AppointmentCreatedIntegrationEvent
        {
            AppointmentId = domainEvent.AppointmentId,
            PatientId = domainEvent.PatientId.Value,
            StaffId = domainEvent.StaffId.Value,
            StartTime = domainEvent.AppointmentTime.StartTime,
            EndTime = domainEvent.AppointmentTime.EndTime,
            OccurredOn = domainEvent.OccurredOn
        };

        var payloadJson = JsonSerializer.Serialize(integrationEvent, IntegrationEventJson.Options);
        await outboxWriter.EnqueueAsync(
            "appointment.created",
            typeof(AppointmentCreatedIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
