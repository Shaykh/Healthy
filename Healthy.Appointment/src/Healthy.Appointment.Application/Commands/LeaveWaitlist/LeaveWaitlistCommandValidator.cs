using FluentValidation;

namespace Healthy.Appointment.Application.Commands.LeaveWaitlist;

/// <summary>Valide la sortie de la liste d'attente.</summary>
public sealed class LeaveWaitlistCommandValidator : AbstractValidator<LeaveWaitlistCommand>
{
    public LeaveWaitlistCommandValidator()
    {
        RuleFor(x => x.EntryId).NotEmpty();
    }
}
