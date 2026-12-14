using Healthy.Compliance.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Compliance.Application.Queries.GetConsentRequirements;

/// <summary>Requête des textes et versions de consentement en vigueur (<c>getConsentRequirements</c>, anonyme).</summary>
public sealed record GetConsentRequirementsQuery : IQuery<Result<ConsentRequirementsResponse>>;
