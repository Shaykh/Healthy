using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Application.Commands.MarkNotificationAsRead;

/// <summary>
/// Handler de la commande de marquage d'une notification comme lue.
/// </summary>
public sealed class MarkNotificationAsReadCommandHandler(INotificationRepository repository)
    : ICommandHandler<MarkNotificationAsReadCommand>
{
    public async Task<Result> HandleAsync(MarkNotificationAsReadCommand command, CancellationToken cancellationToken)
    {
        var result = await repository.GetByIdAsync(command.Id, cancellationToken);
        if (result.IsFailure)
            return result;

        var notification = result.Value;
        notification.MarkAsRead();

        return await repository.UpdateAsync(notification, cancellationToken);
    }
}
