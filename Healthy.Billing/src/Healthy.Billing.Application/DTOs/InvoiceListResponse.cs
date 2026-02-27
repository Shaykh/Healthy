namespace Healthy.Billing.Application.DTOs;

/// <summary>
/// Response for paginated invoice list.
/// </summary>
public sealed record InvoiceListResponse
{
    public IReadOnlyList<InvoiceResponse> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
}
