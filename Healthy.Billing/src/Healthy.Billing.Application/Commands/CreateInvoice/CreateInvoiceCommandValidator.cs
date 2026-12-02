using FluentValidation;
using Healthy.Billing.Domain;

namespace Healthy.Billing.Application.Commands.CreateInvoice;

/// <summary>
/// Validateur de <c>CreateInvoiceCommand</c>.
/// </summary>
public sealed class CreateInvoiceCommandValidator : AbstractValidator<CreateInvoiceCommand>
{
    public CreateInvoiceCommandValidator()
    {
        RuleFor(x => x.PatientId)
            .NotEmpty()
            .WithMessage("Patient ID is required.");

        RuleFor(x => x.Status)
            .IsInEnum()
            .WithMessage("Status must be a valid invoice status (Draft, Issued, Paid, Cancelled).");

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
