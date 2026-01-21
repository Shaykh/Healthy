using FluentValidation;

namespace Healthy.Appointment.Application.Queries.GetAppointmentById;

/// <summary>
/// Validator for GetAppointmentByIdQuery.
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
