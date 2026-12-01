using FluentValidation;

namespace Healthy.Notification.Application.Queries.GetNotificationById;

/// <summary>
/// Validateur de <c>GetNotificationByIdQuery</c>.
/// </summary>
public sealed class GetNotificationByIdQueryValidator : AbstractValidator<GetNotificationByIdQuery>
{
    public GetNotificationByIdQueryValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty()
            .WithMessage("Notification Id is required.");
    }
}
