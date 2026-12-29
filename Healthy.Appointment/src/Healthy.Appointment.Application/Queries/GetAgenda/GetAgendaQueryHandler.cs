using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Microsoft.Extensions.Options;

namespace Healthy.Appointment.Application.Queries.GetAgenda;

/// <summary>
/// Agenda d'une période (US-041, RG-047, D7) : plages déroulées par jour (y compris celles non réservables en ligne), blocages et rendez-vous actifs ou non
/// de la période (itération 16). Toutes les lectures se font sous la RLS de l'établissement actif : rien d'un autre établissement
/// n'est lu ni révélé. Droits par <see cref="IAgendaAccess.ResolveReadScopeAsync"/> (POL-153) ; heures en <c>Africa/Abidjan</c> (RG-048, fuseau en configuration).
/// </summary>
public sealed class GetAgendaQueryHandler(IAgendaAccess access, IAgendaRepository repository, IAppointmentRepository appointments, IOptions<AgendaOptions> options, TimeProvider clock)
    : IQueryHandler<GetAgendaQuery, Result<AgendaResponse>>
{
    /// <summary>Fenêtre maximale d'une lecture d'agenda : six semaines (vue mois).</summary>
    public const int MaximumWindowDays = 42;

    public async Task<Result<AgendaResponse>> HandleAsync(GetAgendaQuery query, CancellationToken cancellationToken)
    {
        if (query.From is not { } rawFrom || query.To is not { } rawTo)
            return Result.Failure<AgendaResponse>(AgendaErrors.InvalidAgendaQuery("The from and to parameters are required."));

        var from = AgendaFormats.ToUtc(rawFrom);
        var to = AgendaFormats.ToUtc(rawTo);
        if (to <= from)
            return Result.Failure<AgendaResponse>(AgendaErrors.InvalidAgendaQuery("The end of the period must be after its start."));
        if (to - from > TimeSpan.FromDays(MaximumWindowDays))
            return Result.Failure<AgendaResponse>(AgendaErrors.InvalidAgendaQuery($"The period cannot exceed {MaximumWindowDays} days."));

        var scope = await access.ResolveReadScopeAsync(query.ProfessionalIds, cancellationToken);
        if (scope.IsFailure)
            return Result.Failure<AgendaResponse>(scope.Error);

        var rules = await repository.ListRulesAsync(scope.Value, query.SiteId, cancellationToken);
        var blocks = await repository.ListBlocksAsync(scope.Value, from, to, cancellationToken);
        var booked = await appointments.ListByRangeAsync(scope.Value, from, to, cancellationToken);

        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone);
        var availability = AgendaOccurrence.Expand(rules, from, to, timeZone)
            .Select(o => new AgendaAvailabilityResponse(o.RuleId, o.ProfessionalId, o.SiteId, o.Start, o.End, o.OnlineBooking))
            .ToList();

        return Result.Success(new AgendaResponse(from, to, availability, blocks.Select(b => b.ToBlockResponse()).ToList(), booked.Select(a => a.ToResponse(clock.GetUtcNow().UtcDateTime)).ToList()));
    }
}
