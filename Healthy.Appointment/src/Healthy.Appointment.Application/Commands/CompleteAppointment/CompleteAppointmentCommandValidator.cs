using FluentValidation;

namespace Healthy.Appointment.Application.Commands.CompleteAppointment;

/// <summary>
/// Validator for CompleteAppointmentCommand.
/// </summary>
public sealed class CompleteAppointmentCommandValidator : AbstractValidator<CompleteAppointmentCommand>
{
    public CompleteAppointmentCommandValidator()
    {
        RuleFor(x => x.AppointmentId)
            .NotEmpty()
            .WithMessage("Appointment ID is required.");
    }
}
