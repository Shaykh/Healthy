using System.Text.Json;
using Healthy.Shared.Application.Cqrs;
using Healthy.Appointment.Domain.Events;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;
using IOutboxWriter = Healthy.Shared.Application.Common.IOutboxWriter;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

public sealed class AppointmentCompletedEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<AppointmentCompletedEventHandler> logger)
    : IDomainEventHandler<AppointmentCompletedEvent>
{
    public async Task HandleAsync(AppointmentCompletedEvent domainEvent, CancellationToken cancellationToken)
    {
        logger.LogInformation("Appointment completed: AppointmentId={AppointmentId}, PatientId={PatientId}", domainEvent.AppointmentId, domainEvent.PatientId);

        var integrationEvent = new AppointmentCompletedIntegrationEvent
        {
            AppointmentId = domainEvent.AppointmentId,
            PatientId = domainEvent.PatientId,
            OccurredOn = domainEvent.OccurredOn
        };

        var payloadJson = JsonSerializer.Serialize(integrationEvent, IntegrationEventJson.Options);
        await outboxWriter.EnqueueAsync(
            "appointment.completed",
            typeof(AppointmentCompletedIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
