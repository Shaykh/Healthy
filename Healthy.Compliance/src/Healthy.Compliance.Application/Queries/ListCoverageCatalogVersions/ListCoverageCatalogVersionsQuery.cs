using Healthy.Compliance.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Compliance.Application.Queries.ListCoverageCatalogVersions;

/// <summary>Requête de l'historique des versions du catalogue CMU (<c>listCoverageCatalogVersions</c>, POL-192).</summary>
public sealed record ListCoverageCatalogVersionsQuery : IQuery<Result<IReadOnlyList<CoverageCatalogVersionSummaryResponse>>>;
