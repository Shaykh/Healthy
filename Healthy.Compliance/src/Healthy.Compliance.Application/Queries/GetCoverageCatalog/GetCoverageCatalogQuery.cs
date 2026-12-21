using Healthy.Compliance.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Compliance.Application.Queries.GetCoverageCatalog;

/// <summary>Requête du catalogue CMU en vigueur (<c>getCoverageCatalog</c>, anonyme, POL-100).</summary>
public sealed record GetCoverageCatalogQuery : IQuery<Result<CoverageCatalogResponse>>;
