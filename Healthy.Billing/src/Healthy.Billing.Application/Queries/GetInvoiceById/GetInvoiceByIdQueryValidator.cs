using FluentValidation;

namespace Healthy.Billing.Application.Queries.GetInvoiceById;

/// <summary>
/// Validateur de <c>GetInvoiceByIdQuery</c>.
/// </summary>
public sealed class GetInvoiceByIdQueryValidator : AbstractValidator<GetInvoiceByIdQuery>
{
    public GetInvoiceByIdQueryValidator()
    {
        RuleFor(x => x.InvoiceId)
            .NotEmpty()
            .WithMessage("Invoice ID is required.");
    }
}
