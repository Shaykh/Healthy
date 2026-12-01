using FluentValidation;

namespace Healthy.Appointment.Application.Queries.GetAppointmentsByPatientId;

/// <summary>
/// Validateur de <c>GetAppointmentsByPatientIdQuery</c>.
/// </summary>
public sealed class GetAppointmentsByPatientIdQueryValidator : AbstractValidator<GetAppointmentsByPatientIdQuery>
{
    public GetAppointmentsByPatientIdQueryValidator()
    {
        RuleFor(x => x.PatientId)
            .NotEmpty()
            .WithMessage("Patient ID is required.");
    }
}
