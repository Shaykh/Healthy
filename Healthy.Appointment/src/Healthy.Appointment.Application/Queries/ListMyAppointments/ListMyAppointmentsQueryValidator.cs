using FluentValidation;

namespace Healthy.Appointment.Application.Queries.ListMyAppointments;

/// <summary>Valide la pagination ; la portée est contrôlée par le gestionnaire (code <c>appointment.invalid_query</c>).</summary>
public sealed class ListMyAppointmentsQueryValidator : AbstractValidator<ListMyAppointmentsQuery>
{
    public ListMyAppointmentsQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}
