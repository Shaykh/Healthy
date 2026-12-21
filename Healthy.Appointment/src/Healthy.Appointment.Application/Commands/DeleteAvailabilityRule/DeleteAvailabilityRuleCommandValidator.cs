using FluentValidation;

namespace Healthy.Appointment.Application.Commands.DeleteAvailabilityRule;

/// <summary>Validateur de <see cref="DeleteAvailabilityRuleCommand"/>.</summary>
public sealed class DeleteAvailabilityRuleCommandValidator : AbstractValidator<DeleteAvailabilityRuleCommand>
{
    public DeleteAvailabilityRuleCommandValidator()
    {
        RuleFor(x => x.RuleId).NotEmpty();
    }
}
