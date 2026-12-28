using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;
using Microsoft.Extensions.Options;

namespace Healthy.Appointment.Application.Queries.ListAvailableSlots;

/// <summary>
/// Calcule les créneaux libres (D3, RG-030, RG-031, RG-033, RG-048). La route est anonyme : aucun établissement actif. Les établissements du praticien viennent de la vue
/// système <c>professional_availability_windows</c> ; pour chacun, le contexte d'établissement est positionné (<see cref="IEstablishmentContextAccessor.Use"/>) pour lire ses plages.
/// Les périodes occupées du praticien, de tous les établissements, se lisent par la vue système <c>professional_occupied_periods</c> (début et fin seulement) : un blocage ou un
/// rendez-vous dans une clinique retire aussi les créneaux du cabinet sans rien révéler de la clinique. Les actes, appartenances,
/// paramètres et sites sont ceux de l'établissement de l'acte. Un praticien ou un acte inconnu, suspendu, non publié ou non réservable en ligne donne une liste vide (rien n'est révélé).
/// </summary>
/// <remarks>
/// Les dépôts sont injectés avant les blocs <c>Use</c> : c'est sans effet de bord ici, car le contexte EF n'ouvre pas de connexion qu'il garde entre deux requêtes (aucune
/// transaction ni <c>OpenConnection</c> autour de ces blocs) ; l'intercepteur de RLS relit le contexte d'établissement à chaque ouverture.
/// </remarks>
public sealed class ListAvailableSlotsQueryHandler(
    IProfessionalWindowsReader windows,
    IAgendaRepository repository,
    IListingRepository listings,
    IEstablishmentContextAccessor contextAccessor,
    IOptions<AgendaOptions> options,
    IOptions<BookingOptions> booking,
    TimeProvider clock) : IQueryHandler<ListAvailableSlotsQuery, Result<IReadOnlyList<SlotResponse>>>
{
    private const int DefaultWindowDays = 7;
    private const int MaximumWindowDays = 31;

    public async Task<Result<IReadOnlyList<SlotResponse>>> HandleAsync(ListAvailableSlotsQuery query, CancellationToken cancellationToken)
    {
        if (query.ProfessionalId is not { } professionalId || professionalId == Guid.Empty)
            return Fail(AgendaErrors.InvalidSlotQuery("The professionalId parameter is required."));
        if (query.ActId is not { } actId || actId == Guid.Empty)
            return Fail(AgendaErrors.InvalidSlotQuery("The actId parameter is required."));

        var now = clock.GetUtcNow().UtcDateTime;
        var from = query.From is { } f ? AgendaFormats.ToUtc(f) : now;
        var to = query.To is { } t ? AgendaFormats.ToUtc(t) : from.AddDays(DefaultWindowDays);
        if (to <= from)
            return Fail(AgendaErrors.InvalidSlotQuery("The end of the window must be after its start."));
        if (to - from > TimeSpan.FromDays(MaximumWindowDays))
            return Fail(AgendaErrors.InvalidSlotQuery($"The window cannot exceed {MaximumWindowDays} days."));

        // Fiche du praticien non publiée (D8, REV-15-005) : aucune ligne reçue = non publiée.
        if (await listings.GetAsync(ListingEntry.ProfessionalKind, professionalId, cancellationToken) is not { Published: true })
            return Success([]);

        var state = await repository.GetProfessionalStateAsync(professionalId, cancellationToken);
        if (state is not null && state.IsSuspendedAt(now))
            return Success([]);

        var establishments = (await windows.ListAsync(professionalId, cancellationToken)).Select(w => w.EstablishmentId).Distinct().ToList();
        if (establishments.Count == 0)
            return Success([]);

        // Périodes occupées de tous les établissements (vue système, RG-033) : la RLS cache celles des autres établissements.
        // Marge d'un jour après la fenêtre : un créneau qui commence dans la fenêtre peut finir après sa borne.
        var occupied = (await windows.ListOccupiedPeriodsAsync(professionalId, from, to.AddDays(1), cancellationToken)).ToList();
        AgendaAct? act = null;
        IReadOnlyList<AvailabilityRule> actRules = [];
        var horizonDays = SlotCalculator.DefaultHorizonDays;
        var noticeHours = SlotCalculator.DefaultMinimumNoticeHours;
        var activeSites = new HashSet<Guid>();

        foreach (var establishmentId in establishments)
        {
            using (contextAccessor.Use(establishmentId))
            {
                if (act is not null)
                    continue;

                var candidate = await repository.GetActAsync(actId, cancellationToken);
                if (candidate is not { Deleted: false, OnlineBooking: true } || candidate.ProfessionalId != professionalId)
                    continue;
                if (!(await repository.ListMembershipsAsync(professionalId, cancellationToken)).Any(m => m.IsActivePractitioner))
                    continue;

                if (await listings.GetAsync(ListingEntry.EstablishmentKind, establishmentId, cancellationToken) is not { Published: true })
                    continue;
                var settings = await repository.GetSettingsAsync(cancellationToken);
                if (settings is not null && settings.IsSuspendedAt(now))
                    continue;
                // D6 : sans aucun mode de paiement proposé, l'acte n'est pas réservable en ligne.
                if (!PaymentModeRule.For(candidate.FeeXof, candidate.DepositXof, settings, booking.Value.OnlinePaymentEnabled).Any)
                    continue;

                act = candidate;
                actRules = await repository.ListRulesAsync([professionalId], query.SiteId, cancellationToken);
                if (settings is not null)
                {
                    horizonDays = settings.BookingHorizonDays;
                    noticeHours = settings.MinimumNoticeHours;
                }

                foreach (var siteId in actRules.Select(r => r.SiteId).Distinct())
                {
                    if ((await repository.GetSiteAsync(siteId, cancellationToken)) is { Active: true })
                        activeSites.Add(siteId);
                }
            }
        }

        if (act is null)
            return Success([]);

        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone);
        var slots = SlotCalculator.Compute(
            professionalId, actId, act.DurationMinutes, actRules.Where(r => activeSites.Contains(r.SiteId)), occupied,
            horizonDays, noticeHours, from, to, now, timeZone, onlineOnly: true, query.SiteId);
        return Success(slots.Select(s => s.ToResponse()).ToList());
    }

    private static Result<IReadOnlyList<SlotResponse>> Fail(Error error) => Result.Failure<IReadOnlyList<SlotResponse>>(error);

    private static Result<IReadOnlyList<SlotResponse>> Success(IReadOnlyList<SlotResponse> value) => Result.Success(value);
}
