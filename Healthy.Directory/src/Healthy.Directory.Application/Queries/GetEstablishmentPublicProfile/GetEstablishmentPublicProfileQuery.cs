using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Queries.GetEstablishmentPublicProfile;

/// <summary>Fiche publique d'un établissement (<c>getEstablishmentPublicProfile</c>, POL-100, US-024) ; <c>404</c> <c>directory.not_found</c> s'il n'est pas publié.</summary>
public sealed record GetEstablishmentPublicProfileQuery(Guid EstablishmentId) : IQuery<Result<EstablishmentPublicProfileResponse>>;
