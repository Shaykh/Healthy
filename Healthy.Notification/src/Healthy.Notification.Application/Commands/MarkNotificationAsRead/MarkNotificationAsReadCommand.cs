using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Application.Commands.MarkNotificationAsRead;

/// <summary>
/// Commande de marquage d'une notification comme lue.
/// </summary>
public sealed record MarkNotificationAsReadCommand(Guid Id) : ICommand;
