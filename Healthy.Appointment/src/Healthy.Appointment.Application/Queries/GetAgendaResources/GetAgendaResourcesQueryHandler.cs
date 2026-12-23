using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.GetAgendaResources;

/// <summary>
/// Sites actifs, praticiens actifs non suspendus et actes non supprimés de l'établissement actif (POL-153), lus dans les projections d'Appointment sous la RLS. Un <c>practitioner</c>
/// ou un <c>replacement</c> ne reçoit que lui-même et ses actes ; <c>secretary</c>, <c>reception</c> et <c>establishment_admin</c> reçoivent tout l'établissement. Aucun tarif,
/// e-mail ni rôle n'est exposé.
/// </summary>
public sealed class GetAgendaResourcesQueryHandler(IAgendaAccess access, IAgendaRepository repository, TimeProvider clock)
    : IQueryHandler<GetAgendaResourcesQuery, Result<AgendaResourcesResponse>>
{
    public async Task<Result<AgendaResourcesResponse>> HandleAsync(GetAgendaResourcesQuery query, CancellationToken cancellationToken)
    {
        var scope = await access.ResolveReadScopeAsync(query.ProfessionalId is { } id ? [id] : null, cancellationToken);
        if (scope.IsFailure)
            return Result.Failure<AgendaResourcesResponse>(scope.Error);

        var memberships = await repository.ListMembershipsAsync(cancellationToken);
        var practitionerIds = scope.Value?.ToList()
            ?? memberships.Where(m => m.IsActivePractitioner).Select(m => m.ProfessionalId!.Value).Distinct().ToList();

        var now = clock.GetUtcNow().UtcDateTime;
        var states = (await repository.ListProfessionalStatesAsync(practitionerIds, cancellationToken)).ToDictionary(s => s.Id);
        var practitioners = practitionerIds
            .Where(p => !(states.TryGetValue(p, out var state) && state.IsSuspendedAt(now)))
            .Select(p => new AgendaPractitionerResponse(p, states.TryGetValue(p, out var s) && !string.IsNullOrWhiteSpace(s.DisplayName) ? s.DisplayName! : string.Empty))
            .OrderBy(p => p.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var sites = (await repository.ListSitesAsync(cancellationToken))
            .Where(s => s.Active)
            .Select(s => new AgendaSiteResponse(s.Id, s.Name))
            .OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var visible = practitioners.Select(p => p.ProfessionalId).ToList();
        var acts = (await repository.ListActsAsync(visible, cancellationToken))
            .Select(a => new AgendaActResponse(a.Id, a.ProfessionalId, a.Label, a.DurationMinutes, a.OnlineBooking))
            .ToList();

        return Result.Success(new AgendaResourcesResponse(sites, practitioners, acts));
    }
}
