using System.Text.Json;
using Healthy.Shared.Application.Common;
using Healthy.MedicalRecords.Domain.Events;
using Healthy.Shared.IntegrationEvents.MedicalRecords;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.MedicalRecords.Application.DomainEvents.Handlers;

public sealed class MedicalRecordCreatedEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<MedicalRecordCreatedEventHandler> logger)
    : INotificationHandler<DomainEventNotification<MedicalRecordCreatedEvent>>
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task Handle(DomainEventNotification<MedicalRecordCreatedEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        logger.LogInformation("Medical record created: RecordId={RecordId}, PatientId={PatientId}", domainEvent.RecordId, domainEvent.PatientId);

        var integrationEvent = new MedicalRecordCreatedIntegrationEvent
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
            "medicalrecords.record.created",
            typeof(MedicalRecordCreatedIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
