using System.Text.Json;
using Healthy.Shared.Application.Common;
using Healthy.MedicalRecords.Domain.Events;
using Healthy.Shared.IntegrationEvents.MedicalRecords;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.MedicalRecords.Application.DomainEvents.Handlers;

public sealed class MedicalRecordUpdatedEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<MedicalRecordUpdatedEventHandler> logger)
    : INotificationHandler<DomainEventNotification<MedicalRecordUpdatedEvent>>
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task Handle(DomainEventNotification<MedicalRecordUpdatedEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        logger.LogInformation("Medical record updated: RecordId={RecordId}, PatientId={PatientId}", domainEvent.RecordId, domainEvent.PatientId);

        var integrationEvent = new MedicalRecordUpdatedIntegrationEvent
        {
            RecordId = domainEvent.RecordId,
            PatientId = domainEvent.PatientId,
            RecordType = domainEvent.RecordType,
            Title = domainEvent.Title,
            RecordDate = domainEvent.RecordDate,
            OccurredOn = domainEvent.OccurredOn
        };

        var payloadJson = JsonSerializer.Serialize(integrationEvent, JsonOptions);
        await outboxWriter.EnqueueAsync(
            "healthy.exchange",
            "medicalrecords.record.updated",
            typeof(MedicalRecordUpdatedIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
