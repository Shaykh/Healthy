using FluentValidation;

namespace Healthy.Appointment.Application.Commands.CancelAppointment;

/// <summary>Valide l'identifiant ; le plafond de 500 caractères du motif est contrôlé par le domaine (<c>appointment.invalid_cancellation</c>).</summary>
public sealed class CancelAppointmentCommandValidator : AbstractValidator<CancelAppointmentCommand>
{
    public CancelAppointmentCommandValidator()
    {
        RuleFor(x => x.AppointmentId).NotEmpty();
    }
}
