using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Agenda;

/// <summary>
/// Contrôles partagés par la création et la modification d'une plage : références (site, actes, praticien non suspendu) et chevauchement (RG-033, D5), tous établissements
/// confondus. Le chevauchement dans l'établissement actif se lit par le dépôt (identifiants connus, la plage modifiée est exclue) ; les autres établissements, masqués par la
/// RLS, se lisent par la vue système <c>professional_availability_windows</c>.
/// </summary>
internal sealed class AvailabilityRuleChecker(IAgendaRepository repository, IProfessionalWindowsReader windows, IEstablishmentContext context, TimeProvider clock)
{
    /// <summary>Le site est connu et actif dans l'établissement actif, chaque acte existe, appartient au praticien et n'est pas supprimé, le praticien n'est pas suspendu.</summary>
    public async Task<Result> CheckReferencesAsync(Guid professionalId, Guid siteId, IReadOnlyCollection<Guid> actIds, CancellationToken cancellationToken)
    {
        var state = await repository.GetProfessionalStateAsync(professionalId, cancellationToken);
        if (state is not null && state.IsSuspendedAt(clock.GetUtcNow().UtcDateTime))
            return Result.Failure(AgendaErrors.InvalidAvailabilityRule("The practitioner is suspended."));

        var site = await repository.GetSiteAsync(siteId, cancellationToken);
        if (site is not { Active: true })
            return Result.Failure(AgendaErrors.InvalidAvailabilityRule("The site is unknown in the active establishment or inactive."));

        foreach (var actId in actIds.Distinct())
        {
            var act = await repository.GetActAsync(actId, cancellationToken);
            if (act is null || act.Deleted || act.ProfessionalId != professionalId)
                return Result.Failure(AgendaErrors.InvalidAvailabilityRule("An act is not an act of the practitioner in the active establishment."));
        }

        return Result.Success();
    }

    /// <summary>Refuse la plage candidate si elle recoupe une autre plage du praticien, quel que soit l'établissement (<paramref name="ignoredRuleId"/> : la plage en cours de modification).</summary>
    public async Task<Result> CheckOverlapAsync(
        Guid professionalId, Guid? ignoredRuleId, int weekday, TimeOnly startTime, TimeOnly endTime, DateOnly? validFrom, DateOnly? validTo, CancellationToken cancellationToken)
    {
        var activeEstablishment = context.EstablishmentId;
        var conflicts = new List<AvailabilityConflict>();

        var own = await repository.ListRulesAsync([professionalId], null, cancellationToken);
        foreach (var rule in own.Where(r => r.Id != ignoredRuleId))
        {
            var window = new AvailabilityWindow(professionalId, rule.EstablishmentId, rule.Weekday, rule.StartTime, rule.EndTime, rule.ValidFrom, rule.ValidTo);
            if (window.Overlaps(weekday, startTime, endTime, validFrom, validTo))
                conflicts.Add(new AvailabilityConflict(rule.Weekday, rule.StartTime, rule.EndTime, SameEstablishment: true));
        }

        foreach (var window in await windows.ListAsync(professionalId, cancellationToken))
        {
            if (window.EstablishmentId == activeEstablishment)
                continue;

            if (window.Overlaps(weekday, startTime, endTime, validFrom, validTo))
                conflicts.Add(new AvailabilityConflict(window.Weekday, window.StartTime, window.EndTime, SameEstablishment: false));
        }

        return conflicts.Count == 0 ? Result.Success() : Result.Failure(AgendaErrors.AvailabilityOverlap(conflicts));
    }

    /// <summary>Lit les heures <c>HH:mm</c> d'une plage ; <c>appointment.invalid_availability_rule</c> si elles sont mal formées.</summary>
    public static Result<(TimeOnly Start, TimeOnly End)> ParseTimes(string? startTime, string? endTime)
    {
        if (!AgendaFormats.TryParseTime(startTime, out var start) || !AgendaFormats.TryParseTime(endTime, out var end))
            return Result.Failure<(TimeOnly, TimeOnly)>(AgendaErrors.InvalidAvailabilityRule("Times must use the HH:mm format."));

        return Result.Success((start, end));
    }
}
