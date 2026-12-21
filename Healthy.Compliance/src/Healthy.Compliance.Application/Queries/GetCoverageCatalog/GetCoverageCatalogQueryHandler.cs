using Healthy.Compliance.Application.DTOs;
using Healthy.Compliance.Domain;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Compliance.Application.Queries.GetCoverageCatalog;

/// <summary>Sert la version en vigueur du catalogue CMU, avec sa date de mise à jour (RG-029) ; <c>404</c> tant que rien n'est importé.</summary>
public sealed class GetCoverageCatalogQueryHandler(ICoverageCatalogRepository repository)
    : IQueryHandler<GetCoverageCatalogQuery, Result<CoverageCatalogResponse>>
{
    public async Task<Result<CoverageCatalogResponse>> HandleAsync(GetCoverageCatalogQuery query, CancellationToken cancellationToken)
    {
        var current = await repository.GetCurrentAsync(cancellationToken);
        return current is null
            ? Result.Failure<CoverageCatalogResponse>(ComplianceErrors.CoverageCatalogMissing)
            : Result.Success(CoverageCatalogResponse.From(current));
    }
}
