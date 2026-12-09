using FluentValidation;

namespace Healthy.Staff.Application.Commands.UpdateAct;

/// <summary>Validateur de <see cref="UpdateActCommand"/> (forme ; la durée est contrôlée par le domaine, code <c>staff.act_duration_invalid</c>).</summary>
public sealed class UpdateActCommandValidator : AbstractValidator<UpdateActCommand>
{
    public UpdateActCommandValidator()
    {
        RuleFor(x => x.ActId).NotEmpty();
        RuleFor(x => x.ProfessionalId).NotEmpty();
        RuleFor(x => x.Label).MaximumLength(200);
    }
}
