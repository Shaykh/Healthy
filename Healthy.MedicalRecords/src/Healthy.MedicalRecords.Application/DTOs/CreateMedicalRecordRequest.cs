namespace Healthy.MedicalRecords.Application.DTOs;

public sealed record CreateMedicalRecordRequest
{
    public Guid PatientId { get; init; }
    public string RecordType { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Content { get; init; } = string.Empty;
    public DateTime RecordDate { get; init; }
}
