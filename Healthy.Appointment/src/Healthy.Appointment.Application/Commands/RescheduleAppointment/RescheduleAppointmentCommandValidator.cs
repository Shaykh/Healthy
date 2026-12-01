using FluentValidation;

namespace Healthy.Appointment.Application.Commands.RescheduleAppointment;

/// <summary>
/// Validateur de <c>RescheduleAppointmentCommand</c>.
/// </summary>
public sealed class RescheduleAppointmentCommandValidator : AbstractValidator<RescheduleAppointmentCommand>
{
    public RescheduleAppointmentCommandValidator()
    {
        RuleFor(x => x.AppointmentId)
            .NotEmpty()
            .WithMessage("Appointment ID is required.");

        RuleFor(x => x.NewStartTime)
            .NotEmpty()
            .WithMessage("New start time is required.");

        RuleFor(x => x.NewEndTime)
            .NotEmpty()
            .WithMessage("New end time is required.")
            .GreaterThan(x => x.NewStartTime)
            .WithMessage("New end time must be after new start time.");
    }
}
