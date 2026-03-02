using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Application.Commands.MarkNotificationAsRead;

/// <summary>
/// Command to mark a notification as read.
/// </summary>
public sealed record MarkNotificationAsReadCommand(Guid Id) : ICommand;
