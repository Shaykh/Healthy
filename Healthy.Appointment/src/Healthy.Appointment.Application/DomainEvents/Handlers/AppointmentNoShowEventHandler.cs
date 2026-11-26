using System.Text.Json;
using Healthy.Appointment.Domain.Events;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.DomainEvents.Handlers;

public sealed class AppointmentNoShowEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<AppointmentNoShowEventHandler> logger)
    : IDomainEventHandler<AppointmentNoShowEvent>
{
    public async Task HandleAsync(AppointmentNoShowEvent domainEvent, CancellationToken cancellationToken)
    {
        logger.LogInformation("Appointment marked as no-show: AppointmentId={AppointmentId}", domainEvent.AppointmentId);

        var integrationEvent = new AppointmentNoShowIntegrationEvent
        {
            AppointmentId = domainEvent.AppointmentId,
            PatientId = domainEvent.PatientId,
            OccurredOn = domainEvent.OccurredOn
        };

        var payloadJson = JsonSerializer.Serialize(integrationEvent, IntegrationEventJson.Options);
        await outboxWriter.EnqueueAsync(
            "appointment.noshow",
            typeof(AppointmentNoShowIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
