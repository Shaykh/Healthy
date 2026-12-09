using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Mappings;
using Healthy.Directory.Domain;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Queries.ListReferentials;

/// <summary>
/// Liste un référentiel. <c>includeInactive</c> n'est honoré que pour un rôle de plateforme (back-office) : un appelant anonyme ou patient ne voit que les entrées
/// actives (US-015 critère 1 : une entrée désactivée n'est plus proposée).
/// </summary>
public sealed class ListReferentialsQueryHandler(IReferentialRepository repository, ICurrentUser user)
    : IQueryHandler<ListReferentialsQuery, Result<IReadOnlyList<ReferentialItemResponse>>>
{
    public async Task<Result<IReadOnlyList<ReferentialItemResponse>>> HandleAsync(ListReferentialsQuery query, CancellationToken cancellationToken)
    {
        if (!ReferentialKinds.All.Contains(query.Kind))
            return Result.Failure<IReadOnlyList<ReferentialItemResponse>>(DirectoryErrors.UnknownReferentialKind(query.Kind));

        var includeInactive = query.IncludeInactive && user.IsAuthenticated && user.PlatformRoles.Count > 0;
        var entries = await repository.ListAsync(query.Kind, includeInactive, cancellationToken);
        return Result.Success<IReadOnlyList<ReferentialItemResponse>>(entries.Select(entry => entry.ToResponse()).ToList());
    }
}
