using FluentValidation;
using Healthy.Billing.Domain;

namespace Healthy.Billing.Application.Commands.UpdateInvoice;

/// <summary>
/// Validateur de <c>UpdateInvoiceCommand</c>.
/// </summary>
public sealed class UpdateInvoiceCommandValidator : AbstractValidator<UpdateInvoiceCommand>
{
    public UpdateInvoiceCommandValidator()
    {
        RuleFor(x => x.InvoiceId)
            .NotEmpty()
            .WithMessage("Invoice ID is required.");

        RuleFor(x => x.Status)
            .IsInEnum()
            .WithMessage("Status must be a valid invoice status.");

        RuleFor(x => x.Amount)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Amount cannot be negative.");

        RuleFor(x => x.Currency)
            .NotEmpty()
            .WithMessage("Currency is required.")
            .MaximumLength(10)
            .WithMessage("Currency cannot exceed 10 characters.");

        RuleFor(x => x.Amount)
            .Must((command, amount) => MonetaryRules.HasValidPrecision(amount, command.Currency))
            .WithMessage(MonetaryRules.XofDecimalsMessage);

        RuleFor(x => x.Description)
            .MaximumLength(2000)
            .WithMessage("Description cannot exceed 2000 characters.")
            .When(x => x.Description != null);
    }
}
