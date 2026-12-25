using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.ListMyWaitlistEntries;

/// <summary>Liste les inscriptions actives du patient connecté et de ses personnes à charge, ou d'un seul d'entre eux (<c>404</c> hors portée).</summary>
public sealed class ListMyWaitlistEntriesQueryHandler(ICurrentUser user, IGuardianshipDirectory guardianships, IWaitlistRepository waitlist, TimeProvider clock)
    : IQueryHandler<ListMyWaitlistEntriesQuery, Result<IReadOnlyList<WaitlistEntryResponse>>>
{
    public async Task<Result<IReadOnlyList<WaitlistEntryResponse>>> HandleAsync(ListMyWaitlistEntriesQuery query, CancellationToken cancellationToken)
    {
        if (user.PatientId is not { } caller)
            return Result.Failure<IReadOnlyList<WaitlistEntryResponse>>(BookingErrors.BookingNotAllowed());

        var patients = new List<Guid> { caller };
        patients.AddRange(await guardianships.ListDependentIdsAsync(caller, cancellationToken));
        if (query.PatientId is { } requested)
        {
            if (!patients.Contains(requested))
                return Result.Failure<IReadOnlyList<WaitlistEntryResponse>>(BookingErrors.PatientNotFound());
            patients = [requested];
        }

        var entries = await waitlist.ListActiveEntriesAsync(patients, clock.GetUtcNow().UtcDateTime, cancellationToken);
        return Result.Success<IReadOnlyList<WaitlistEntryResponse>>(entries.Select(e => e.ToResponse()).ToList());
    }
}
