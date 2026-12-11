using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Queries.AdminSearchEstablishments;

/// <summary>Recherche d'un établissement par nom, quel que soit son statut (<c>adminSearchEstablishments</c>, POL-192, RCT-12-20).</summary>
public sealed record AdminSearchEstablishmentsQuery(string Term) : IQuery<Result<IReadOnlyList<EstablishmentSummaryResponse>>>;
