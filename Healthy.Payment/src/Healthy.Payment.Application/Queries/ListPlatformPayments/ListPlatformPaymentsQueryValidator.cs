using FluentValidation;

namespace Healthy.Payment.Application.Queries.ListPlatformPayments;

/// <summary>Les filtres sont contrôlés par le gestionnaire (code <c>payment.invalid_query</c>).</summary>
public sealed class ListPlatformPaymentsQueryValidator : AbstractValidator<ListPlatformPaymentsQuery>
{
    public ListPlatformPaymentsQueryValidator()
    {
        RuleFor(x => x.Alert).MaximumLength(32);
    }
}
