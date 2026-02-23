namespace Healthy.MedicalRecords.Application.DTOs;

public sealed record MedicalRecordListResponse
{
    public IReadOnlyList<MedicalRecordResponse> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
}
