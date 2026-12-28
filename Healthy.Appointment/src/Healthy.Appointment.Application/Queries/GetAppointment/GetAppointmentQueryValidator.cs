using FluentValidation;

namespace Healthy.Appointment.Application.Queries.GetAppointment;

/// <summary>Valide l'identifiant.</summary>
public sealed class GetAppointmentQueryValidator : AbstractValidator<GetAppointmentQuery>
{
    public GetAppointmentQueryValidator()
    {
        RuleFor(x => x.AppointmentId).NotEmpty();
    }
}
