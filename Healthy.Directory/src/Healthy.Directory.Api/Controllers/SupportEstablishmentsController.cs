using Asp.Versioning;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Queries.SupportGetEstablishments;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Directory.Api.Controllers;

/// <summary>Noms des établissements pour l'écran Support (POL-193, <c>x-service: Directory</c>, RCT-12-21).</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/support/establishments")]
public sealed class SupportEstablishmentsController : ControllerBase
{
    /// <summary>Résumés des établissements dont les identifiants sont donnés (<c>supportGetEstablishments</c>) ; un identifiant inconnu est absent ; aucune entrée au journal d'audit.</summary>
    [HttpGet]
    [Authorize(Policy = Policies.SupportAccounts)]
    [ProducesResponseType(typeof(IReadOnlyList<EstablishmentSummaryResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetByIds(
        [FromServices] IQueryHandler<SupportGetEstablishmentsQuery, Result<IReadOnlyList<EstablishmentSummaryResponse>>> handler,
        [FromQuery] string? ids,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new SupportGetEstablishmentsQuery(ids ?? string.Empty), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }
}
