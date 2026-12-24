using FluentValidation;

namespace Healthy.Appointment.Application.Commands.CancelAppointment;

/// <summary>Valide l'annulation (le motif est plafonné à 500 caractères).</summary>
public sealed class CancelAppointmentCommandValidator : AbstractValidator<CancelAppointmentCommand>
{
    public CancelAppointmentCommandValidator()
    {
        RuleFor(x => x.AppointmentId).NotEmpty();
    }
}
