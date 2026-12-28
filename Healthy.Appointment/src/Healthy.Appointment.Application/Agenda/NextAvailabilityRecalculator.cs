using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Healthy.Appointment.Application.Agenda;

/// <summary>
/// Implémentation de <see cref="INextAvailabilityRecalculator"/> (D8). Pour un praticien de l'établissement actif : sites de ses plages (sites inactifs exclus), actes réservables en
/// ligne, paramètres de l'établissement (défauts 60 jours et 2 heures) et périodes occupées de <b>tous</b> les établissements (vue système, RG-033) ; praticien suspendu ou sans
/// appartenance active : aucune disponibilité. La valeur est comparée à la dernière publiée de chaque site ; en cas de changement, la ligne de <c>next_availabilities</c> est mise à
/// jour et l'événement écrit par <see cref="IOutboxWriter"/>, dans le même enregistrement. Un site sans valeur ni ligne ne publie rien.
/// </summary>
public sealed class NextAvailabilityRecalculator(
    IAgendaRepository repository,
    IProfessionalWindowsReader windows,
    IEstablishmentContext context,
    IEstablishmentContextAccessor contextAccessor,
    IOutboxWriter outbox,
    IUnitOfWork unitOfWork,
    IOptions<AgendaOptions> options,
    IOptions<BookingOptions> booking,
    TimeProvider clock,
    ILogger<NextAvailabilityRecalculator> logger) : INextAvailabilityRecalculator
{
    /// <summary>Clé de routage de l'événement.</summary>
    public const string RoutingKey = "appointment.slots-changed";

    /// <inheritdoc />
    public async Task RecomputeAsync(Guid professionalId, CancellationToken cancellationToken = default)
    {
        var establishmentId = context.EstablishmentId ?? throw new InvalidOperationException("The next availability is computed inside an establishment context.");
        var now = clock.GetUtcNow().UtcDateTime;

        var computed = await ComputeAsync(professionalId, now, cancellationToken);
        var published = await repository.ListNextAvailabilitiesAsync(professionalId, cancellationToken);

        var changed = false;
        foreach (var siteId in computed.Keys.Union(published.Select(p => p.SiteId)))
        {
            DateTime? value = computed.TryGetValue(siteId, out var found) ? found : null;
            var existing = published.FirstOrDefault(p => p.SiteId == siteId);
            if (existing is null)
            {
                if (value is null)
                    continue;

                await repository.AddNextAvailabilityAsync(NextAvailability.Create(establishmentId, professionalId, siteId, value, now), cancellationToken);
            }
            else if (!existing.Publish(value, now))
            {
                continue;
            }

            await outbox.EnqueueAsync(
                RoutingKey,
                new SlotsChangedIntegrationEvent { ProfessionalId = professionalId, SiteId = siteId, NextAvailableAt = value, EstablishmentId = establishmentId, OccurredOn = now },
                cancellationToken);
            changed = true;
        }

        if (changed)
            await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task TryRecomputeAsync(Guid professionalId, CancellationToken cancellationToken = default)
    {
        try
        {
            await RecomputeAsync(professionalId, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Next availability of professional {ProfessionalId} could not be recomputed; the hourly task will correct it.", professionalId);
        }
    }

    /// <inheritdoc />
    public async Task RecomputeEstablishmentAsync(CancellationToken cancellationToken = default)
    {
        var professionals = (await repository.ListRulesAsync(null, null, cancellationToken)).Select(r => r.ProfessionalId).ToHashSet();
        foreach (var professionalId in professionals)
            await RecomputeAsync(professionalId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task RecomputeEverywhereAsync(Guid professionalId, CancellationToken cancellationToken = default)
    {
        var establishments = (await windows.ListAsync(professionalId, cancellationToken)).Select(w => w.EstablishmentId).Distinct().ToList();
        foreach (var establishmentId in establishments)
        {
            using (contextAccessor.Use(establishmentId))
                await RecomputeAsync(professionalId, cancellationToken);
        }
    }

    private async Task<IReadOnlyDictionary<Guid, DateTime>> ComputeAsync(Guid professionalId, DateTime now, CancellationToken cancellationToken)
    {
        var none = new Dictionary<Guid, DateTime>();
        var state = await repository.GetProfessionalStateAsync(professionalId, cancellationToken);
        if (state is not null && state.IsSuspendedAt(now))
            return none;
        if (!(await repository.ListMembershipsAsync(professionalId, cancellationToken)).Any(m => m.IsActivePractitioner))
            return none;

        var rules = await repository.ListRulesAsync([professionalId], null, cancellationToken);
        var activeSites = new HashSet<Guid>();
        foreach (var siteId in rules.Select(r => r.SiteId).Distinct())
        {
            if (await repository.GetSiteAsync(siteId, cancellationToken) is { Active: true })
                activeSites.Add(siteId);
        }

        var activeRules = rules.Where(r => activeSites.Contains(r.SiteId)).ToList();
        if (activeRules.Count == 0)
            return none;

        var settings = await repository.GetSettingsAsync(cancellationToken);
        if (settings is not null && settings.IsSuspendedAt(now))
            return none;

        var horizonDays = settings?.BookingHorizonDays ?? SlotCalculator.DefaultHorizonDays;
        var noticeHours = settings?.MinimumNoticeHours ?? SlotCalculator.DefaultMinimumNoticeHours;
        // D6 : seuls comptent les actes pour lesquels un mode de paiement est proposé (règle unique).
        var acts = (await repository.ListActsAsync(professionalId, cancellationToken))
            .Where(a => PaymentModeRule.For(a.FeeXof, a.DepositXof, settings, booking.Value.OnlinePaymentEnabled).Any)
            .ToList();
        var occupied = (await windows.ListOccupiedPeriodsAsync(professionalId, now, now.AddDays(horizonDays + 1), cancellationToken)).ToList();
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone);

        return NextAvailabilityCalculator.FirstPerSite(professionalId, acts, activeRules, occupied, horizonDays, noticeHours, now, timeZone);
    }
}
