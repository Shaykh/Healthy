using FluentValidation;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Application.Commands.MarkNotificationRead;

/// <summary>Marque lue une de mes notifications (<c>markNotificationRead</c>).</summary>
public sealed record MarkNotificationReadCommand(Guid NotificationId) : ICommand;

/// <summary>Identifiant requis.</summary>
public sealed class MarkNotificationReadCommandValidator : AbstractValidator<MarkNotificationReadCommand>
{
    public MarkNotificationReadCommandValidator() => RuleFor(x => x.NotificationId).NotEmpty();
}

/// <summary><c>404</c> <c>notification.not_found</c> pour une notification inconnue ou d'un autre.</summary>
public sealed class MarkNotificationReadCommandHandler(ICurrentUser user, IAppNotificationRepository notifications, IUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<MarkNotificationReadCommand>
{
    public async Task<Result> HandleAsync(MarkNotificationReadCommand command, CancellationToken cancellationToken)
    {
        var notification = user.PatientId is { } patientId ? await notifications.GetAsync(command.NotificationId, patientId, cancellationToken) : null;
        if (notification is null)
            return Result.Failure(Error.NotFound("notification.not_found", "Notification", command.NotificationId));

        notification.MarkRead(clock.GetUtcNow().UtcDateTime);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
