namespace Healthy.Shared.IntegrationEvents.MedicalRecords;

public sealed record MedicalRecordCreatedIntegrationEvent : IntegrationEvent
{
    public Guid RecordId { get; init; }
    public Guid PatientId { get; init; }
    public string RecordType { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public DateTime RecordDate { get; init; }
}
