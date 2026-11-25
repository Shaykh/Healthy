using System.Text.Json;
using Healthy.MedicalRecords.Domain.Events;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.MedicalRecords;
using Healthy.Shared.Application.Cqrs;
using Microsoft.Extensions.Logging;
using IOutboxWriter = Healthy.Shared.Application.Common.IOutboxWriter;

namespace Healthy.MedicalRecords.Application.DomainEvents.Handlers;

public sealed class MedicalRecordCreatedEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<MedicalRecordCreatedEventHandler> logger)
    : IDomainEventHandler<MedicalRecordCreatedEvent>
{
    public async Task HandleAsync(MedicalRecordCreatedEvent domainEvent, CancellationToken cancellationToken)
    {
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

        var payloadJson = JsonSerializer.Serialize(integrationEvent, IntegrationEventJson.Options);
        await outboxWriter.EnqueueAsync(
            "medicalrecords.record.created",
            typeof(MedicalRecordCreatedIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
