using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;
using Microsoft.Extensions.Options;

namespace Healthy.Appointment.Application.Booking;

/// <summary>Cible d'une réservation résolue : établissement de l'acte, acte, site, conditions de l'établissement et modes de paiement proposés.</summary>
public sealed record BookingTarget(Guid EstablishmentId, AgendaAct Act, string SiteName, string ProfessionalDisplayName, int FreeCancellationHours, PaymentOffer Offer);

/// <summary>Créneau retenu : début et fin (UTC).</summary>
public sealed record PlannedSlot(DateTime Start, DateTime End);

/// <summary>Résolution et contrôle d'un créneau avant réservation (D3, D8, RG-030 à RG-033).</summary>
public interface IBookingPlanner
{
    /// <summary>
    /// Résout l'acte d'un praticien sur un site : <c>409</c> <c>appointment.not_bookable</c> si la fiche du praticien ou de l'établissement n'est pas publiée (aucune ligne reçue = non publiée),
    /// si le praticien ou l'établissement est suspendu, si l'acte est inconnu, supprimé, d'un autre praticien ou non réservable en ligne, si le site est inconnu ou inactif,
    /// ou si aucun mode de paiement n'est proposé (D6).
    /// </summary>
    Task<Result<BookingTarget>> ResolveAsync(Guid professionalId, Guid siteId, Guid actId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Comme <see cref="ResolveAsync"/>, sans exiger de mode de paiement proposé : déplacement d'un rendez-vous déjà payé en ligne, dont le paiement est reporté (RG-037).
    /// </summary>
    Task<Result<BookingTarget>> ResolvePrepaidAsync(Guid professionalId, Guid siteId, Guid actId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Contrôle le créneau demandé : <c>400</c> <c>appointment.invalid_slot</c> s'il n'est pas sur la grille d'une plage ou si l'identifiant de contrôle diffère ;
    /// <c>409</c> <c>appointment.not_bookable</c> hors délai minimal, horizon ou plage non réservable en ligne ; <c>409</c> <c>appointment.slot_unavailable</c> (avec trois alternatives) s'il est occupé.
    /// <paramref name="ownPeriod"/> est la période du rendez-vous déplacé, qui ne compte pas comme occupée.
    /// </summary>
    Task<Result<PlannedSlot>> PlanAsync(BookingTarget target, Guid professionalId, Guid siteId, DateTime start, Guid slotId, (DateTime Start, DateTime End)? ownPeriod, CancellationToken cancellationToken = default);

    /// <summary>
    /// Les trois créneaux libres suivants du même acte et du même site après <paramref name="start"/> (US-031 c1), calculés à neuf : règles relues, périodes occupées relues par la vue système
    /// (donc après l'échec d'une écriture, y compris celle qui vient de gagner la course).
    /// </summary>
    Task<IReadOnlyList<FreeSlot>> ListAlternativesAsync(BookingTarget target, Guid professionalId, Guid siteId, DateTime start, (DateTime Start, DateTime End)? ownPeriod, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class BookingPlanner(
    IProfessionalWindowsReader windows,
    IAgendaRepository repository,
    IListingRepository listings,
    IEstablishmentContextAccessor contextAccessor,
    IOptions<AgendaOptions> options,
    IOptions<BookingOptions> booking,
    TimeProvider clock) : IBookingPlanner
{
    private const int DefaultFreeCancellationHours = 24;
    private const int AlternativeCount = 3;
    private const int AlternativeWindowDays = 30;

    /// <inheritdoc />
    public Task<Result<BookingTarget>> ResolveAsync(Guid professionalId, Guid siteId, Guid actId, CancellationToken cancellationToken = default) =>
        ResolveAsync(professionalId, siteId, actId, requirePaymentMode: true, cancellationToken);

    /// <inheritdoc />
    public Task<Result<BookingTarget>> ResolvePrepaidAsync(Guid professionalId, Guid siteId, Guid actId, CancellationToken cancellationToken = default) =>
        ResolveAsync(professionalId, siteId, actId, requirePaymentMode: false, cancellationToken);

    private async Task<Result<BookingTarget>> ResolveAsync(Guid professionalId, Guid siteId, Guid actId, bool requirePaymentMode, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var professionalListing = await listings.GetAsync(ListingEntry.ProfessionalKind, professionalId, cancellationToken);
        if (professionalListing is not { Published: true })
            return Result.Failure<BookingTarget>(BookingErrors.NotBookable("The practitioner is not published."));

        var state = await repository.GetProfessionalStateAsync(professionalId, cancellationToken);
        if (state is not null && state.IsSuspendedAt(now))
            return Result.Failure<BookingTarget>(BookingErrors.NotBookable("The practitioner is suspended."));

        var establishments = (await windows.ListAsync(professionalId, cancellationToken)).Select(w => w.EstablishmentId).Distinct().ToList();
        foreach (var establishmentId in establishments)
        {
            using (contextAccessor.Use(establishmentId))
            {
                var act = await repository.GetActAsync(actId, cancellationToken);
                if (act is not { Deleted: false, OnlineBooking: true } || act.ProfessionalId != professionalId)
                    continue;
                if (!(await repository.ListMembershipsAsync(professionalId, cancellationToken)).Any(m => m.IsActivePractitioner))
                    continue;

                var establishmentListing = await listings.GetAsync(ListingEntry.EstablishmentKind, establishmentId, cancellationToken);
                if (establishmentListing is not { Published: true })
                    return Result.Failure<BookingTarget>(BookingErrors.NotBookable("The establishment is not published."));

                var settings = await repository.GetSettingsAsync(cancellationToken);
                if (settings is not null && settings.IsSuspendedAt(now))
                    return Result.Failure<BookingTarget>(BookingErrors.NotBookable("The establishment is suspended."));
                var offer = PaymentModeRule.For(act.FeeXof, act.DepositXof, settings, booking.Value.OnlinePaymentEnabled);
                if (requirePaymentMode && !offer.Any)
                    return Result.Failure<BookingTarget>(BookingErrors.NotBookable("No payment mode is offered for this act."));

                if (await repository.GetSiteAsync(siteId, cancellationToken) is not { Active: true } site)
                    return Result.Failure<BookingTarget>(BookingErrors.NotBookable("The site is unknown or inactive."));

                return Result.Success(new BookingTarget(
                    establishmentId, act, site.Name, state?.DisplayName ?? professionalListing.DisplayName, settings?.FreeCancellationHours ?? DefaultFreeCancellationHours, offer));
            }
        }

        return Result.Failure<BookingTarget>(BookingErrors.NotBookable("The act is unknown, deleted, not bookable online or not offered by this practitioner."));
    }

    /// <inheritdoc />
    public async Task<Result<PlannedSlot>> PlanAsync(
        BookingTarget target, Guid professionalId, Guid siteId, DateTime start, Guid slotId, (DateTime Start, DateTime End)? ownPeriod, CancellationToken cancellationToken = default)
    {
        var utcStart = AgendaFormats.ToUtc(start);
        if (slotId != SlotId.Create(professionalId, siteId, target.Act.Id, utcStart))
            return Result.Failure<PlannedSlot>(BookingErrors.InvalidSlot("The slot identifier does not match the requested slot."));

        var now = clock.GetUtcNow().UtcDateTime;
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone);
        IReadOnlyList<AvailabilityRule> rules;
        int horizonDays;
        int noticeHours;
        using (contextAccessor.Use(target.EstablishmentId))
        {
            rules = await repository.ListRulesAsync([professionalId], siteId, cancellationToken);
            var settings = await repository.GetSettingsAsync(cancellationToken);
            horizonDays = settings?.BookingHorizonDays ?? SlotCalculator.DefaultHorizonDays;
            noticeHours = settings?.MinimumNoticeHours ?? SlotCalculator.DefaultMinimumNoticeHours;
        }

        var duration = target.Act.DurationMinutes;
        var to = utcStart.AddSeconds(1);

        // Passe 1 : la grille des plages, sans condition de délai ni de réservation en ligne.
        if (SlotCalculator.Compute(professionalId, target.Act.Id, duration, rules, [], 3650, 0, utcStart, to, utcStart.AddDays(-1), timeZone, onlineOnly: false, siteId).Count == 0)
            return Result.Failure<PlannedSlot>(BookingErrors.InvalidSlot("The requested start is not on the grid of an availability rule."));

        // Passe 2 : réservable en ligne, délai minimal et horizon.
        if (SlotCalculator.Compute(professionalId, target.Act.Id, duration, rules, [], horizonDays, noticeHours, utcStart, to, now, timeZone, onlineOnly: true, siteId).Count == 0)
            return Result.Failure<PlannedSlot>(BookingErrors.NotBookable("The slot is outside the booking horizon, before the minimal notice or not bookable online."));

        // Passe 3 : périodes occupées de tous les établissements (RG-033).
        var occupied = await ListOccupiedAsync(professionalId, utcStart, ownPeriod, cancellationToken);
        var free = SlotCalculator.Compute(professionalId, target.Act.Id, duration, rules, occupied, horizonDays, noticeHours, utcStart, to, now, timeZone, onlineOnly: true, siteId);
        if (free.Count > 0)
            return Result.Success(new PlannedSlot(utcStart, utcStart.AddMinutes(duration)));

        return Result.Failure<PlannedSlot>(BookingErrors.SlotUnavailable(await ListAlternativesAsync(target, professionalId, siteId, utcStart, ownPeriod, cancellationToken)));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<FreeSlot>> ListAlternativesAsync(
        BookingTarget target, Guid professionalId, Guid siteId, DateTime start, (DateTime Start, DateTime End)? ownPeriod, CancellationToken cancellationToken = default)
    {
        var utcStart = AgendaFormats.ToUtc(start);
        var now = clock.GetUtcNow().UtcDateTime;
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone);
        IReadOnlyList<AvailabilityRule> rules;
        int horizonDays;
        int noticeHours;
        using (contextAccessor.Use(target.EstablishmentId))
        {
            rules = await repository.ListRulesAsync([professionalId], siteId, cancellationToken);
            var settings = await repository.GetSettingsAsync(cancellationToken);
            horizonDays = settings?.BookingHorizonDays ?? SlotCalculator.DefaultHorizonDays;
            noticeHours = settings?.MinimumNoticeHours ?? SlotCalculator.DefaultMinimumNoticeHours;
        }

        var occupied = await ListOccupiedAsync(professionalId, utcStart, ownPeriod, cancellationToken);
        return SlotCalculator.Compute(
                professionalId, target.Act.Id, target.Act.DurationMinutes, rules, occupied, horizonDays, noticeHours, utcStart, utcStart.AddDays(AlternativeWindowDays), now, timeZone, onlineOnly: true, siteId)
            .Where(s => s.Start != utcStart)
            .OrderBy(s => s.Start)
            .Take(AlternativeCount)
            .ToList();
    }

    private async Task<List<(DateTime Start, DateTime End)>> ListOccupiedAsync(Guid professionalId, DateTime utcStart, (DateTime Start, DateTime End)? ownPeriod, CancellationToken cancellationToken) =>
        (await windows.ListOccupiedPeriodsAsync(professionalId, utcStart.AddDays(-1), utcStart.AddDays(AlternativeWindowDays + 1), cancellationToken))
            .Where(o => ownPeriod is not { } own || !(o.Start == own.Start && o.End == own.End))
            .ToList();
}
