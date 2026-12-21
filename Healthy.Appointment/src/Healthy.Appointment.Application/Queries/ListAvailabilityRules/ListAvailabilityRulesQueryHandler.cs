using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Mappings;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Queries.ListAvailabilityRules;

/// <summary>
/// Liste les plages (D7) : sans <c>professionalId</c>, le praticien connecté (<c>practitioner</c>) ou tous ceux de l'établissement (<c>secretary</c>, <c>establishment_admin</c>) ;
/// un confrère : <c>403</c> ; un praticien étranger à l'établissement actif : <c>404</c>.
/// </summary>
public sealed class ListAvailabilityRulesQueryHandler(IAgendaAccess access, IAgendaRepository repository)
    : IQueryHandler<ListAvailabilityRulesQuery, Result<IReadOnlyList<AvailabilityRuleResponse>>>
{
    public async Task<Result<IReadOnlyList<AvailabilityRuleResponse>>> HandleAsync(ListAvailabilityRulesQuery query, CancellationToken cancellationToken)
    {
        var scope = await access.ResolveScopeAsync(query.ProfessionalId, cancellationToken);
        if (scope.IsFailure)
            return Result.Failure<IReadOnlyList<AvailabilityRuleResponse>>(scope.Error);

        IReadOnlyCollection<Guid>? professionals = scope.Value is { } id ? [id] : null;
        var rules = await repository.ListRulesAsync(professionals, query.SiteId, cancellationToken);
        return Result.Success<IReadOnlyList<AvailabilityRuleResponse>>(rules.Select(r => r.ToResponse()).ToList());
    }
}
