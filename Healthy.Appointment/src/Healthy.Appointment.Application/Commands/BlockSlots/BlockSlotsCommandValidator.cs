using FluentValidation;

namespace Healthy.Appointment.Application.Commands.BlockSlots;

/// <summary>Validateur de <see cref="BlockSlotsCommand"/> (le contrôle de la période est fait par le handler, code <c>appointment.invalid_block</c>).</summary>
public sealed class BlockSlotsCommandValidator : AbstractValidator<BlockSlotsCommand>
{
    public BlockSlotsCommandValidator()
    {
        RuleFor(x => x.ProfessionalId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}
