using FluentValidation;

namespace Healthy.Appointment.Application.Queries.GetAppointmentById;

/// <summary>
/// Validateur de <c>GetAppointmentByIdQuery</c>.
/// </summary>
public sealed class GetAppointmentByIdQueryValidator : AbstractValidator<GetAppointmentByIdQuery>
{
    public GetAppointmentByIdQueryValidator()
    {
        RuleFor(x => x.AppointmentId)
            .NotEmpty()
            .WithMessage("Appointment ID is required.");
    }
}
