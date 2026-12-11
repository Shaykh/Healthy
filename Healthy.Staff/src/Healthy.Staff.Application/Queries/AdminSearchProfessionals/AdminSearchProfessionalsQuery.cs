using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;

namespace Healthy.Staff.Application.Queries.AdminSearchProfessionals;

/// <summary>Recherche d'un professionnel par nom, prénom ou e-mail, quel que soit son statut (<c>adminSearchProfessionals</c>, POL-192, RCT-12-20).</summary>
public sealed record AdminSearchProfessionalsQuery(string Term) : IQuery<Result<IReadOnlyList<AdminProfessionalSummaryResponse>>>;
