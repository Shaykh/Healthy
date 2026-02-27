using FluentValidation;

namespace Healthy.Billing.Application.Commands.DeleteInvoice;

/// <summary>
/// Validator for DeleteInvoiceCommand.
/// </summary>
public sealed class DeleteInvoiceCommandValidator : AbstractValidator<DeleteInvoiceCommand>
{
    public DeleteInvoiceCommandValidator()
    {
        RuleFor(x => x.InvoiceId)
            .NotEmpty()
            .WithMessage("Invoice ID is required.");
    }
}
