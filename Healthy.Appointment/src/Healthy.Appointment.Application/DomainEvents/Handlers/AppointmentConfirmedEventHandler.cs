using System.Text.Json;
using Healthy.Shared.Application.Cqrs;
using Healthy.Appointment.Domain.Events;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;
using IOutboxWriter = Healthy.Shared.Application.Common.IOutboxWriter;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

public sealed class AppointmentConfirmedEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<AppointmentConfirmedEventHandler> logger)
    : IDomainEventHandler<AppointmentConfirmedEvent>
{
    public async Task HandleAsync(AppointmentConfirmedEvent domainEvent, CancellationToken cancellationToken)
    {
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
