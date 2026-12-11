using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Application.DTOs;

namespace Healthy.Staff.Application.Queries.SupportSearchProfessionals;

/// <summary>Recherche d'un compte professionnel par adresse e-mail pour le support (<c>supportSearchProfessionals</c>, POL-193, RG-019).</summary>
public sealed record SupportSearchProfessionalsQuery(string Email) : IQuery<Result<IReadOnlyList<SupportProfessionalAccountResponse>>>;
