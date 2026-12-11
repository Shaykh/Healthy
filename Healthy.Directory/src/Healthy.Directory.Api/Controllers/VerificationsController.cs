using Asp.Versioning;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Queries.GetEstablishmentForVerification;
using Healthy.Directory.Application.Queries.ListPendingEstablishmentVerifications;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Directory.Api.Controllers;

/// <summary>File et dossiers de vérification des établissements (POL-190, <c>x-service: Directory</c>).</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/verifications/establishments")]
public sealed class VerificationsController : ControllerBase
{
    /// <summary>Établissements en attente de vérification (<c>listPendingEstablishmentVerifications</c>).</summary>
    [HttpGet]
    [Authorize(Policy = Policies.VerifyAccounts)]
    [ProducesResponseType(typeof(PagedResult<VerificationResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListPending(
        [FromServices] IQueryHandler<ListPendingEstablishmentVerificationsQuery, Result<PagedResult<VerificationResponse>>> handler,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await handler.HandleAsync(new ListPendingEstablishmentVerificationsQuery(page, pageSize), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Dossier d'un établissement (<c>getEstablishmentForVerification</c>).</summary>
    [HttpGet("{establishmentId:guid}")]
    [Authorize(Policy = Policies.VerifyAccounts)]
    [ProducesResponseType(typeof(EstablishmentVerificationFileResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFile(
        [FromServices] IQueryHandler<GetEstablishmentForVerificationQuery, Result<EstablishmentVerificationFileResponse>> handler,
        Guid establishmentId,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetEstablishmentForVerificationQuery(establishmentId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }
}
