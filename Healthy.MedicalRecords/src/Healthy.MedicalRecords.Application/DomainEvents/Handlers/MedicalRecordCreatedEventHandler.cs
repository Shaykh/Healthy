using Healthy.Shared.Application.Common;
using Healthy.MedicalRecords.Domain.Events;
using Healthy.Shared.IntegrationEvents.MedicalRecords;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Healthy.MedicalRecords.Application.DomainEvents.Handlers;

public sealed class MedicalRecordCreatedEventHandler(
    IMessagePublisher messagePublisher,
    ILogger<MedicalRecordCreatedEventHandler> logger)
    : INotificationHandler<DomainEventNotification<MedicalRecordCreatedEvent>>
{
    public async Task Handle(DomainEventNotification<MedicalRecordCreatedEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        logger.LogInformation(
            "Medical record created: RecordId={RecordId}, PatientId={PatientId}",
            domainEvent.RecordId,
            domainEvent.PatientId);

        try
        {
            var integrationEvent = new MedicalRecordCreatedIntegrationEvent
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
                "medicalrecords.record.created",
                cancellationToken);

            logger.LogInformation("MedicalRecordCreatedEvent published to RabbitMQ: RecordId={RecordId}", domainEvent.RecordId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to publish MedicalRecordCreatedEvent to RabbitMQ: RecordId={RecordId}", domainEvent.RecordId);
            throw;
        }
    }
}
