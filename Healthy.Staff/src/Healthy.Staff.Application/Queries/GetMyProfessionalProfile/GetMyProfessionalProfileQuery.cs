using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;

namespace Healthy.Staff.Application.Queries.GetMyProfessionalProfile;

/// <summary>Profil du professionnel connecté (<c>getMyProfessionalProfile</c>, POL-140, <c>self</c> : clé <c>sub</c> du jeton).</summary>
public sealed record GetMyProfessionalProfileQuery : IQuery<Result<ProfessionalResponse>>;
