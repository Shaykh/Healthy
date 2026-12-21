using Healthy.Compliance.Application.DTOs;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Compliance.Application.Queries.ListCoverageCatalogVersions;

/// <summary>Liste les versions du catalogue, de la plus récente (en vigueur) à la plus ancienne.</summary>
public sealed class ListCoverageCatalogVersionsQueryHandler(ICoverageCatalogRepository repository)
    : IQueryHandler<ListCoverageCatalogVersionsQuery, Result<IReadOnlyList<CoverageCatalogVersionSummaryResponse>>>
{
    public async Task<Result<IReadOnlyList<CoverageCatalogVersionSummaryResponse>>> HandleAsync(ListCoverageCatalogVersionsQuery query, CancellationToken cancellationToken)
    {
        var versions = await repository.ListAsync(cancellationToken);
        IReadOnlyList<CoverageCatalogVersionSummaryResponse> summaries = versions
            .Select((v, index) => new CoverageCatalogVersionSummaryResponse(
                v.Id, v.Source, v.ReferenceDate, v.ImportedAt, v.ImportedBy, v.CoveredServices.Count, v.ConventionedEstablishmentIds.Length, index == 0))
            .ToList();
        return Result.Success(summaries);
    }
}
