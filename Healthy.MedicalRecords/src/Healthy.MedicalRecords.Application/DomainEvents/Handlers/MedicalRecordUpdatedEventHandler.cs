using System.Text.Json;
using Healthy.MedicalRecords.Domain.Events;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.MedicalRecords;
using Healthy.Shared.Application.Cqrs;
using Microsoft.Extensions.Logging;
using IOutboxWriter = Healthy.Shared.Application.Common.IOutboxWriter;

namespace Healthy.MedicalRecords.Application.DomainEvents.Handlers;

public sealed class MedicalRecordUpdatedEventHandler(
    IOutboxWriter outboxWriter,
    ILogger<MedicalRecordUpdatedEventHandler> logger)
    : IDomainEventHandler<MedicalRecordUpdatedEvent>
{
    public async Task HandleAsync(MedicalRecordUpdatedEvent domainEvent, CancellationToken cancellationToken)
    {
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

        var payloadJson = JsonSerializer.Serialize(integrationEvent, IntegrationEventJson.Options);
        await outboxWriter.EnqueueAsync(
            "medicalrecords.record.updated",
            typeof(MedicalRecordUpdatedIntegrationEvent).FullName!,
            payloadJson,
            cancellationToken);
    }
}
