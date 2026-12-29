namespace Healthy.Notification.Application.DTOs;

/// <summary><c>Notification</c> du contrat (US-046).</summary>
public sealed record AppNotificationResponse(
    Guid Id, string Title, string Body, string Kind, Guid? AppointmentId, Guid? WaitlistOfferId, DateTime OccurredAt, DateTime? ReadAt);

/// <summary><c>PagedNotifications</c> du contrat ; <c>UnreadCount</c> compte les non lues de toutes les pages.</summary>
public sealed record PagedAppNotificationsResponse(IReadOnlyList<AppNotificationResponse> Items, int Page, int PageSize, int TotalCount, int UnreadCount);

/// <summary><c>NotificationPreferences</c> du contrat.</summary>
public sealed record NotificationPreferencesResponse(bool Reminders, bool Email);
