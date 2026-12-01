using FluentValidation;

namespace Healthy.Appointment.Application.Commands.CreateAppointment;

/// <summary>
/// Validateur de <c>CreateAppointmentCommand</c>.
/// </summary>
public sealed class CreateAppointmentCommandValidator : AbstractValidator<CreateAppointmentCommand>
{
    public CreateAppointmentCommandValidator()
    {
        RuleFor(x => x.PatientId)
            .NotEmpty()
            .WithMessage("Patient ID is required.");

        RuleFor(x => x.StaffId)
            .NotEmpty()
            .WithMessage("Staff ID is required.");

        RuleFor(x => x.StaffCode)
            .NotEmpty()
            .WithMessage("Staff code is required.")
            .MaximumLength(10)
            .WithMessage("Staff code cannot exceed 10 characters.");

        RuleFor(x => x.StartTime)
            .NotEmpty()
            .WithMessage("Start time is required.")
            .Must(BeInTheFuture)
            .WithMessage("Start time must be in the future.");

        RuleFor(x => x.EndTime)
            .NotEmpty()
            .WithMessage("End time is required.")
            .GreaterThan(x => x.StartTime)
            .WithMessage("End time must be after start time.");

        RuleFor(x => x.Notes)
            .MaximumLength(1000)
            .WithMessage("Notes cannot exceed 1000 characters.")
            .When(x => x.Notes != null);
    }

    private static bool BeInTheFuture(DateTime dateTime)
    {
        return dateTime > DateTime.UtcNow;
    }
}
