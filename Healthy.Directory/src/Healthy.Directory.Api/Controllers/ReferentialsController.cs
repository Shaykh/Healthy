using Asp.Versioning;
using Healthy.Directory.Api.Contracts;
using Healthy.Directory.Application.Commands.UpsertReferential;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Queries.ListReferentials;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Directory.Api.Controllers;

/// <summary>Référentiels (spécialités, professions, communes, quartiers ; <c>x-service: Directory</c>).</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/directory/referentials")]
public sealed class ReferentialsController : ControllerBase
{
    /// <summary>Entrées d'un référentiel (<c>listReferentials</c>, public) ; <c>includeInactive</c> n'est honoré que pour le back-office.</summary>
    [HttpGet("{kind}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<ReferentialItemResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromServices] IQueryHandler<ListReferentialsQuery, Result<IReadOnlyList<ReferentialItemResponse>>> handler,
        string kind,
        [FromQuery] bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        var result = await handler.HandleAsync(new ListReferentialsQuery(kind, includeInactive), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Crée ou modifie une entrée de référentiel (<c>upsertReferential</c>, POL-192).</summary>
    [HttpPut("{kind}/{code}")]
    [Authorize(Policy = Policies.AdministerPlatform)]
    [ProducesResponseType(typeof(ReferentialItemResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Upsert(
        [FromServices] ICommandHandler<UpsertReferentialCommand, Result<ReferentialItemResponse>> handler,
        string kind,
        string code,
        [FromBody] ReferentialRequest request,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new UpsertReferentialCommand(kind, code, request.Label ?? string.Empty, request.ParentCode, request.Active ?? true, request.RequiresOrderRegistration), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }
}
