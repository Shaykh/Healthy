namespace Healthy.Staff.Application.DTOs;

/// <summary>
/// Response for a paginated list of staff members.
/// </summary>
public sealed record StaffListResponse
{
    public IReadOnlyList<StaffResponse> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
}
