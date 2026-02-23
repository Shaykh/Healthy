using Healthy.Shared.Domain.Events;

namespace Healthy.MedicalRecords.Domain.Events;

public sealed record MedicalRecordCreatedEvent(
    Guid RecordId,
    Guid PatientId,
    string RecordType,
    string Title,
    DateTime RecordDate) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
