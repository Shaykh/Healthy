using FluentValidation;

namespace Healthy.Appointment.Application.Commands.ConfirmAppointment;

/// <summary>
/// Validateur de <c>ConfirmAppointmentCommand</c>.
/// </summary>
public sealed class ConfirmAppointmentCommandValidator : AbstractValidator<ConfirmAppointmentCommand>
{
    public ConfirmAppointmentCommandValidator()
    {
        RuleFor(x => x.AppointmentId)
            .NotEmpty()
            .WithMessage("Appointment ID is required.");
    }
}
