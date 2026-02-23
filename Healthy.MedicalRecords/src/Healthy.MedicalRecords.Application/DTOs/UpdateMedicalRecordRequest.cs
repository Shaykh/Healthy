namespace Healthy.MedicalRecords.Application.DTOs;

public sealed record UpdateMedicalRecordRequest
{
    public string Title { get; init; } = string.Empty;
    public string Content { get; init; } = string.Empty;
    public DateTime RecordDate { get; init; }
}
