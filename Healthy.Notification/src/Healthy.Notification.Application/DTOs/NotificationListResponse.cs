namespace Healthy.Notification.Application.DTOs;

/// <summary>
/// Paginated list of notifications.
/// </summary>
public sealed record NotificationListResponse
{
    public IReadOnlyList<NotificationResponse> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
}
