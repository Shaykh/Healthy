using FluentValidation;

namespace Healthy.Payment.Application.Queries.ListEstablishmentPayments;

/// <summary>Les filtres sont contrôlés par le gestionnaire (code <c>payment.invalid_query</c>).</summary>
public sealed class ListEstablishmentPaymentsQueryValidator : AbstractValidator<ListEstablishmentPaymentsQuery>
{
    public ListEstablishmentPaymentsQueryValidator()
    {
        RuleFor(x => x.AppointmentCode).MaximumLength(32);
    }
}
