using Asp.Versioning;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Queries.AdminSearchEstablishments;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Directory.Api.Controllers;

/// <summary>Recherche d'établissements par l'administrateur de plateforme (POL-192, <c>x-service: Directory</c>, RCT-12-20).</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/admin/establishments")]
public sealed class AdminEstablishmentsController : ControllerBase
{
    /// <summary>Recherche d'un établissement par nom, quel que soit son statut (<c>adminSearchEstablishments</c>) ; aucune entrée au journal d'audit.</summary>
    [HttpGet]
    [Authorize(Policy = Policies.AdministerPlatform)]
    [ProducesResponseType(typeof(IReadOnlyList<EstablishmentSummaryResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Search(
        [FromServices] IQueryHandler<AdminSearchEstablishmentsQuery, Result<IReadOnlyList<EstablishmentSummaryResponse>>> handler,
        [FromQuery] string? q,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new AdminSearchEstablishmentsQuery(q ?? string.Empty), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }
}
