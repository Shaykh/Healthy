using FluentValidation;

namespace Healthy.Inventory.Application.Commands.AdjustItemQuantity;

public sealed class AdjustItemQuantityCommandValidator : AbstractValidator<AdjustItemQuantityCommand>
{
    public AdjustItemQuantityCommandValidator()
    {
        RuleFor(x => x.ItemId)
            .NotEmpty()
            .WithMessage("Item ID is required.");
    }
}
