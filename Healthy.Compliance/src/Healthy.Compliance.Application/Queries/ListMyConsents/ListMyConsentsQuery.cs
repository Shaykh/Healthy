using Healthy.Compliance.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Compliance.Application.Queries.ListMyConsents;

/// <summary>Requête de l'historique des consentements (<c>listMyConsents</c>).</summary>
/// <param name="PatientId">Personne à charge concernée ; absent, le demandeur.</param>
public sealed record ListMyConsentsQuery(Guid? PatientId) : IQuery<Result<ConsentsResponse>>;
