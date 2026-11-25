using System.Text.Json;
using Healthy.Shared.Application.Cqrs;
using Healthy.Appointment.Domain.Events;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;
using IOutboxWriter = Healthy.Shared.Application.Common.IOutboxWriter;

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
