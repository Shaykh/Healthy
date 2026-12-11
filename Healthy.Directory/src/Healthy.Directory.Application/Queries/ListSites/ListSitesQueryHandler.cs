using Healthy.Directory.Application.Common;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Mappings;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Queries.ListSites;

/// <summary>ABAC <c>active-establishment</c> (404 hors portée), puis liste des sites.</summary>
public sealed class ListSitesQueryHandler(IEstablishmentRepository repository, IAccessGuard accessGuard)
    : IQueryHandler<ListSitesQuery, Result<IReadOnlyList<SiteResponse>>>
{
    public async Task<Result<IReadOnlyList<SiteResponse>>> HandleAsync(ListSitesQuery query, CancellationToken cancellationToken)
    {
        var loaded = await EstablishmentScope.LoadActiveAsync(accessGuard.IsActiveEstablishment(query.EstablishmentId), repository, query.EstablishmentId, cancellationToken);
        if (loaded.IsFailure)
            return Result.Failure<IReadOnlyList<SiteResponse>>(loaded.Error);

        var sites = await repository.GetSitesAsync(query.EstablishmentId, cancellationToken);
        return Result.Success<IReadOnlyList<SiteResponse>>(sites.Select(site => site.ToResponse()).ToList());
    }
}
