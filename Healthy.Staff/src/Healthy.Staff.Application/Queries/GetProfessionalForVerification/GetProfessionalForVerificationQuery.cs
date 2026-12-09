using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;

namespace Healthy.Staff.Application.Queries.GetProfessionalForVerification;

/// <summary>Dossier d'un professionnel pour le back-office (<c>getProfessionalForVerification</c>, POL-190).</summary>
public sealed record GetProfessionalForVerificationQuery(Guid ProfessionalId) : IQuery<Result<ProfessionalResponse>>;
