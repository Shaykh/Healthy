using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.Common;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Mappings;
using Healthy.Staff.Domain.Repositories;

namespace Healthy.Staff.Application.Queries.ListActs;

/// <summary>Liste les actes de l'établissement actif (la RLS et le filtre EF limitent aux lignes de cet établissement).</summary>
public sealed class ListActsQueryHandler(IActRepository acts, IAccessGuard guard, IEstablishmentContext context) : IQueryHandler<ListActsQuery, Result<IReadOnlyList<ActResponse>>>
{
    public async Task<Result<IReadOnlyList<ActResponse>>> HandleAsync(ListActsQuery query, CancellationToken cancellationToken)
    {
        var scope = ActiveEstablishment.Resolve(context, guard.IsActiveEstablishment);
        if (scope.IsFailure)
            return Result.Failure<IReadOnlyList<ActResponse>>(scope.Error);

        var items = await acts.ListAsync(cancellationToken);
        return Result.Success<IReadOnlyList<ActResponse>>(items.Select(a => a.ToResponse()).ToList());
    }
}
