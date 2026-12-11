using Healthy.Directory.Application.Common;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Mappings;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Queries.GetEstablishment;

/// <summary>ABAC <c>active-establishment</c> (404 hors portée), puis lecture de l'établissement avec ses raisons de non-publication (US-009 critère 2).</summary>
public sealed class GetEstablishmentQueryHandler(IEstablishmentRepository repository, IAccessGuard accessGuard)
    : IQueryHandler<GetEstablishmentQuery, Result<EstablishmentResponse>>
{
    public async Task<Result<EstablishmentResponse>> HandleAsync(GetEstablishmentQuery query, CancellationToken cancellationToken)
    {
        var loaded = await EstablishmentScope.LoadActiveAsync(accessGuard.IsActiveEstablishment(query.EstablishmentId), repository, query.EstablishmentId, cancellationToken);
        if (loaded.IsFailure)
            return Result.Failure<EstablishmentResponse>(loaded.Error);

        var establishment = loaded.Value;
        return Result.Success(establishment.ToResponse(await EstablishmentScope.BlockersAsync(repository, establishment, cancellationToken)));
    }
}
