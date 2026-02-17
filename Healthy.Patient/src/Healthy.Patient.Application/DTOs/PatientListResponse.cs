namespace Healthy.Patient.Application.DTOs;

/// <summary>
/// Paginated list of patients.
/// </summary>
public sealed record PatientListResponse
{
    public IReadOnlyList<PatientResponse> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
}
