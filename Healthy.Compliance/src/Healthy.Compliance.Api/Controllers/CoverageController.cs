using Asp.Versioning;
using Healthy.Compliance.Application.DTOs;
using Healthy.Compliance.Application.Queries.GetCoverageCatalog;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Compliance.Api.Controllers;

/// <summary>Catalogue de couverture CMU servi au patient (D9, RG-029), sans authentification.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/coverage")]
[Route("api/v{version:apiVersion}/coverage")]
public sealed class CoverageController : ControllerBase
{
    /// <summary>Sert la version en vigueur du catalogue (<c>getCoverageCatalog</c>, anonyme, POL-100) ; <c>404</c> tant que rien n'est importé.</summary>
    [HttpGet("catalog")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(CoverageCatalogResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(
        [FromServices] IQueryHandler<GetCoverageCatalogQuery, Result<CoverageCatalogResponse>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetCoverageCatalogQuery(), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }
}
