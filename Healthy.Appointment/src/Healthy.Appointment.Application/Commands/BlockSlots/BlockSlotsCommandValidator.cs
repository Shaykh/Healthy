using FluentValidation;

namespace Healthy.Appointment.Application.Commands.BlockSlots;

/// <summary>Validateur de <see cref="BlockSlotsCommand"/> (le contrôle de la période et la longueur du motif sont faits par le domaine, via le handler, code <c>appointment.invalid_block</c>).</summary>
public sealed class BlockSlotsCommandValidator : AbstractValidator<BlockSlotsCommand>
{
    public BlockSlotsCommandValidator()
    {
        RuleFor(x => x.ProfessionalId).NotEmpty();
    }
}
