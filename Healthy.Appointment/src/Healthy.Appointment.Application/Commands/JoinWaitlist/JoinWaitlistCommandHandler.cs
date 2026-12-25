using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Commands.JoinWaitlist;

/// <summary>
/// Inscrit un patient (ou une personne à sa charge, <c>404</c> hors portée) à la liste d'attente d'un praticien publié (D12). Une seule inscription active par patient et praticien
/// (<c>409</c> <c>appointment.already_on_waitlist</c>) ; une inscription échue est close à la réinscription ; fenêtre souhaitée cohérente (<c>400</c> <c>appointment.invalid_waitlist_window</c>).
/// </summary>
public sealed class JoinWaitlistCommandHandler(
    ICurrentUser user,
    IAccessGuard guard,
    IBookingEligibility eligibility,
    IListingRepository listings,
    IWaitlistRepository waitlist,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<JoinWaitlistCommand, Result<WaitlistEntryResponse>>
{
    public async Task<Result<WaitlistEntryResponse>> HandleAsync(JoinWaitlistCommand command, CancellationToken cancellationToken)
    {
        if (user.PatientId is not { } caller)
            return Result.Failure<WaitlistEntryResponse>(BookingErrors.BookingNotAllowed());

        var patientId = command.PatientId ?? caller;
        if ((await guard.IsSelfOrGuardianAsync(patientId, cancellationToken)).IsFailure)
            return Result.Failure<WaitlistEntryResponse>(BookingErrors.PatientNotFound());

        // US-005 c1 puis US-003 c1 : après la portée, avant toute écriture.
        var eligible = await eligibility.CheckConsentAsync(caller, cancellationToken);
        if (eligible.IsSuccess)
            eligible = await eligibility.CheckProfileAsync(patientId, cancellationToken);
        if (eligible.IsFailure)
            return Result.Failure<WaitlistEntryResponse>(eligible.Error);

        var listing = await listings.GetAsync(ListingEntry.ProfessionalKind, command.ProfessionalId, cancellationToken);
        if (listing is not { Published: true })
            return Result.Failure<WaitlistEntryResponse>(BookingErrors.NotBookable("The practitioner is not published."));

        var now = clock.GetUtcNow().UtcDateTime;
        var stored = await waitlist.GetStoredActiveEntryAsync(patientId, command.ProfessionalId, cancellationToken);
        if (stored is not null && stored.IsActiveAt(now))
            return Result.Failure<WaitlistEntryResponse>(BookingErrors.AlreadyOnWaitlist());

        var entry = WaitlistEntry.Create(
            patientId, caller, command.ProfessionalId, listing.DisplayName,
            command.WantedFrom is { } from ? AgendaFormats.ToUtc(from) : null, command.WantedTo is { } to ? AgendaFormats.ToUtc(to) : null, now);
        if (entry.IsFailure)
            return Result.Failure<WaitlistEntryResponse>(entry.Error);

        if (stored is not null)
        {
            // Enregistrée avant l'ajout : l'index unique ne compte que les inscriptions actives.
            stored.Remove();
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        await waitlist.AddAsync(entry.Value, cancellationToken);
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (DuplicateWaitlistEntryException)
        {
            return Result.Failure<WaitlistEntryResponse>(BookingErrors.AlreadyOnWaitlist());
        }

        return Result.Success(entry.Value.ToResponse());
    }
}
