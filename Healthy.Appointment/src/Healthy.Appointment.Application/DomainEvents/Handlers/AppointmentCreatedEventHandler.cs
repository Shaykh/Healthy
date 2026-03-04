using System.Text.Json;
using Healthy.Shared.Application.Common;
using Healthy.Appointment.Domain.Events;
using Healthy.Shared.IntegrationEvents.Appointment;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

public sealed class AppointmentCreatedEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<AppointmentCreatedEventHandler> logger)
    : INotificationHandler<DomainEventNotification<AppointmentCreatedEvent>>
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task Handle(DomainEventNotification<AppointmentCreatedEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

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

        var payloadJson = JsonSerializer.Serialize(integrationEvent, JsonOptions);
        await outboxWriter.EnqueueAsync(
            "healthy.exchange",
            "appointment.created",
            typeof(AppointmentCreatedIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
