using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Queries.GetProfessionalPublicProfile;

/// <summary>Fiche publique d'un praticien (<c>getProfessionalPublicProfile</c>, POL-100, US-023) ; <c>404</c> <c>directory.not_found</c> si elle n'est pas publiée.</summary>
public sealed record GetProfessionalPublicProfileQuery(Guid ProfessionalId) : IQuery<Result<ProfessionalPublicProfileResponse>>;
