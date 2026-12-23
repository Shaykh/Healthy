using FluentValidation;

namespace Healthy.Appointment.Application.Commands.UnblockSlots;

/// <summary>Validateur de <see cref="UnblockSlotsCommand"/>.</summary>
public sealed class UnblockSlotsCommandValidator : AbstractValidator<UnblockSlotsCommand>
{
    public UnblockSlotsCommandValidator()
    {
        RuleFor(x => x.BlockId).NotEmpty();
    }
}
