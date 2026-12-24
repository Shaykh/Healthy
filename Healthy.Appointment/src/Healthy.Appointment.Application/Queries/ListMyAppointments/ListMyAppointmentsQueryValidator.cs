using FluentValidation;

namespace Healthy.Appointment.Application.Queries.ListMyAppointments;

/// <summary>Valide la pagination et la portée.</summary>
public sealed class ListMyAppointmentsQueryValidator : AbstractValidator<ListMyAppointmentsQuery>
{
    public ListMyAppointmentsQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Scope).Must(s => s is null or "upcoming" or "past").WithMessage("The scope must be 'upcoming' or 'past'.");
    }
}
