using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Commands.LeaveWaitlist;

/// <summary>Retire l'inscription du patient ou d'une personne à sa charge ; une inscription hors portée, déjà retirée ou honorée est introuvable (<c>404</c>).</summary>
public sealed class LeaveWaitlistCommandHandler(ICurrentUser user, IAccessGuard guard, IWaitlistRepository waitlist, IUnitOfWork unitOfWork)
    : ICommandHandler<LeaveWaitlistCommand, Result>
{
    public async Task<Result> HandleAsync(LeaveWaitlistCommand command, CancellationToken cancellationToken)
    {
        var entry = user.PatientId is null ? null : await waitlist.GetEntryAsync(command.EntryId, cancellationToken);
        if (entry is null || entry.Status != WaitlistEntry.ActiveStatus || (await guard.IsSelfOrGuardianAsync(entry.PatientId, cancellationToken)).IsFailure)
            return Result.Failure(BookingErrors.WaitlistEntryNotFound(command.EntryId));

        entry.Remove();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
