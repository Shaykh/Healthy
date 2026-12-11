using FluentValidation;

namespace Healthy.Staff.Application.Commands.CreateAct;

/// <summary>Validateur de <see cref="CreateActCommand"/> (forme ; la durée est contrôlée par le domaine, code <c>staff.act_duration_invalid</c>).</summary>
public sealed class CreateActCommandValidator : AbstractValidator<CreateActCommand>
{
    public CreateActCommandValidator()
    {
        RuleFor(x => x.ProfessionalId).NotEmpty();
        RuleFor(x => x.Label).MaximumLength(200);
    }
}
