using FluentValidation;

namespace Healthy.Appointment.Application.Commands.UpdateAvailabilityRule;

/// <summary>Validateur de <see cref="UpdateAvailabilityRuleCommand"/> (le contrôle de forme est fait par le handler, voir <c>CreateAvailabilityRuleCommandValidator</c>).</summary>
public sealed class UpdateAvailabilityRuleCommandValidator : AbstractValidator<UpdateAvailabilityRuleCommand>
{
    public UpdateAvailabilityRuleCommandValidator()
    {
        RuleFor(x => x.RuleId).NotEmpty();
    }
}
