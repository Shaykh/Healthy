using FluentValidation;

namespace Healthy.Appointment.Application.Commands.UpdateAppointmentNotes;

/// <summary>
/// Validator for UpdateAppointmentNotesCommand.
/// </summary>
public sealed class UpdateAppointmentNotesCommandValidator : AbstractValidator<UpdateAppointmentNotesCommand>
{
    public UpdateAppointmentNotesCommandValidator()
    {
        RuleFor(x => x.AppointmentId)
            .NotEmpty()
            .WithMessage("Appointment ID is required.");

        RuleFor(x => x.Notes)
            .MaximumLength(1000)
            .WithMessage("Notes cannot exceed 1000 characters.")
            .When(x => x.Notes != null);
    }
}
