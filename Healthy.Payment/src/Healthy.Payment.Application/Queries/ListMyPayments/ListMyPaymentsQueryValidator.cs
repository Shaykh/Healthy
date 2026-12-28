using FluentValidation;

namespace Healthy.Payment.Application.Queries.ListMyPayments;

/// <summary>Les filtres sont contrôlés par le gestionnaire (code <c>payment.invalid_query</c>) ; la pagination est bornée.</summary>
public sealed class ListMyPaymentsQueryValidator : AbstractValidator<ListMyPaymentsQuery>
{
    public ListMyPaymentsQueryValidator()
    {
        RuleFor(x => x.PatientId).MaximumLength(64);
    }
}
