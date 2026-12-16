using Healthy.Compliance.Application.DTOs;
using Healthy.Compliance.Application.Ports;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Compliance.Application.Queries.GetConsentRequirements;

/// <summary>Renvoie les textes et versions en vigueur, lus dans <c>Consents:CurrentVersions</c> (D4).</summary>
public sealed class GetConsentRequirementsQueryHandler(IConsentCatalog catalog)
    : IQueryHandler<GetConsentRequirementsQuery, Result<ConsentRequirementsResponse>>
{
    public Task<Result<ConsentRequirementsResponse>> HandleAsync(GetConsentRequirementsQuery query, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success(new ConsentRequirementsResponse(
            catalog.Current.Select(c => new ConsentRequirementResponse(c.Kind, c.Version, c.Required, c.Text)).ToList())));
}
