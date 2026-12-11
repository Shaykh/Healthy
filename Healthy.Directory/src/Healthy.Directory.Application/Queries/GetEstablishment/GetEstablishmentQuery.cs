using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Queries.GetEstablishment;

/// <summary>Établissement actif (<c>getEstablishment</c>).</summary>
public sealed record GetEstablishmentQuery(Guid EstablishmentId) : IQuery<Result<EstablishmentResponse>>;
