using Healthy.Shared.Application.Common;
using Healthy.MedicalRecords.Domain.Events;
using Healthy.Shared.IntegrationEvents.MedicalRecords;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.MedicalRecords.Application.DomainEvents.Handlers;

public sealed class MedicalRecordUpdatedEventHandler(
    IMessagePublisher messagePublisher,
    ILogger<MedicalRecordUpdatedEventHandler> logger)
    : INotificationHandler<DomainEventNotification<MedicalRecordUpdatedEvent>>
{
    public async Task Handle(DomainEventNotification<MedicalRecordUpdatedEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        logger.LogInformation(
            "Medical record updated: RecordId={RecordId}, PatientId={PatientId}",
            domainEvent.RecordId,
            domainEvent.PatientId);

        try
        {
            var integrationEvent = new MedicalRecordUpdatedIntegrationEvent
            {
                RecordId = domainEvent.RecordId,
                PatientId = domainEvent.PatientId,
                RecordType = domainEvent.RecordType,
                Title = domainEvent.Title,
                RecordDate = domainEvent.RecordDate,
                OccurredOn = domainEvent.OccurredOn
            };

            await messagePublisher.PublishAsync(
                integrationEvent,
                "healthy.exchange",
                "medicalrecords.record.updated",
                cancellationToken);

            logger.LogInformation("MedicalRecordUpdatedEvent published to RabbitMQ: RecordId={RecordId}", domainEvent.RecordId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to publish MedicalRecordUpdatedEvent to RabbitMQ: RecordId={RecordId}", domainEvent.RecordId);
            throw;
        }
    }
}
