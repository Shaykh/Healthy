namespace Healthy.Notification.Application.DTOs;

/// <summary>
/// Réponse décrivant une notification.
/// </summary>
public sealed record NotificationResponse
{
    public Guid Id { get; init; }
    public Guid TargetId { get; init; }
    public string TargetType { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Body { get; init; } = string.Empty;
    public string Type { get; init; } = string.Empty;
    public string Source { get; init; } = string.Empty;
    public Guid? RelatedEntityId { get; init; }
    public DateTime OccurredAt { get; init; }
    public DateTime? ReadAt { get; init; }
    public DateTime CreatedAt { get; init; }
}
