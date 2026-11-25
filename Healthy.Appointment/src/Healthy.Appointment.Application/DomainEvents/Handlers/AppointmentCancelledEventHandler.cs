using System.Text.Json;
using Healthy.Shared.Application.Cqrs;
using Healthy.Appointment.Domain.Events;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;
using IOutboxWriter = Healthy.Shared.Application.Common.IOutboxWriter;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

public sealed class AppointmentCancelledEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<AppointmentCancelledEventHandler> logger)
    : IDomainEventHandler<AppointmentCancelledEvent>
{
    public async Task HandleAsync(AppointmentCancelledEvent domainEvent, CancellationToken cancellationToken)
    {
        logger.LogInformation("Appointment cancelled: AppointmentId={AppointmentId}, PatientId={PatientId}, Reason={Reason}",
            domainEvent.AppointmentId, domainEvent.PatientId, domainEvent.Reason);

        var integrationEvent = new AppointmentCancelledIntegrationEvent
        {
            AppointmentId = domainEvent.AppointmentId,
            PatientId = domainEvent.PatientId,
            Reason = domainEvent.Reason,
            OccurredOn = domainEvent.OccurredOn
        };

        var payloadJson = JsonSerializer.Serialize(integrationEvent, IntegrationEventJson.Options);
        await outboxWriter.EnqueueAsync(
            "appointment.cancelled",
            typeof(AppointmentCancelledIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
