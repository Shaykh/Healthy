using FluentValidation;

namespace Healthy.Appointment.Application.Queries.SupportListPatientAppointments;

/// <summary>Valide le patient et la pagination.</summary>
public sealed class SupportListPatientAppointmentsQueryValidator : AbstractValidator<SupportListPatientAppointmentsQuery>
{
    public SupportListPatientAppointmentsQueryValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}
