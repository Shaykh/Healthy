using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Queries.ListSites;

/// <summary>Sites de l'établissement actif (<c>listSites</c>).</summary>
public sealed record ListSitesQuery(Guid EstablishmentId) : IQuery<Result<IReadOnlyList<SiteResponse>>>;
