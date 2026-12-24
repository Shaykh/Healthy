using FluentValidation;

namespace Healthy.Appointment.Application.Commands.JoinWaitlist;

/// <summary>Valide la forme d'une inscription.</summary>
public sealed class JoinWaitlistCommandValidator : AbstractValidator<JoinWaitlistCommand>
{
    public JoinWaitlistCommandValidator()
    {
        RuleFor(x => x.ProfessionalId).NotEmpty();
    }
}
