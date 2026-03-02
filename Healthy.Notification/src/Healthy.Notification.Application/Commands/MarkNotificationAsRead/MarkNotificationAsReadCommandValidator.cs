using FluentValidation;

namespace Healthy.Notification.Application.Commands.MarkNotificationAsRead;

/// <summary>
/// Validator for MarkNotificationAsReadCommand.
/// </summary>
public sealed class MarkNotificationAsReadCommandValidator : AbstractValidator<MarkNotificationAsReadCommand>
{
    public MarkNotificationAsReadCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty()
            .WithMessage("Notification Id is required.");
    }
}
