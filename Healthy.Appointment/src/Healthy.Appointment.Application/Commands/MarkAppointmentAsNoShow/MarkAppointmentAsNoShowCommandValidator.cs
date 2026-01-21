using FluentValidation;

namespace Healthy.Appointment.Application.Commands.MarkAppointmentAsNoShow;

/// <summary>
/// Validator for MarkAppointmentAsNoShowCommand.
/// </summary>
public sealed class MarkAppointmentAsNoShowCommandValidator : AbstractValidator<MarkAppointmentAsNoShowCommand>
{
    public MarkAppointmentAsNoShowCommandValidator()
    {
        RuleFor(x => x.AppointmentId)
            .NotEmpty()
            .WithMessage("Appointment ID is required.");
    }
}
