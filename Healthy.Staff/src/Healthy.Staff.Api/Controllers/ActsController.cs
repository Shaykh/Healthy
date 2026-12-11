using Asp.Versioning;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Healthy.Shared.Web.Idempotency;
using Healthy.Staff.Api.Contracts;
using Healthy.Staff.Application.Commands.CreateAct;
using Healthy.Staff.Application.Commands.UpdateAct;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Queries.ListActs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Staff.Api.Controllers;

/// <summary>Actes de l'établissement actif (<c>x-service: Staff</c>, POL-141) : ABAC <c>own-agenda</c> dans le handler, <c>404</c> hors portée.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/acts")]
public sealed class ActsController : ControllerBase
{
    /// <summary>Actes de l'établissement actif (<c>listActs</c>).</summary>
    [HttpGet]
    [Authorize(Policy = Policies.ManageActs)]
    [ProducesResponseType(typeof(IReadOnlyList<ActResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromServices] IQueryHandler<ListActsQuery, Result<IReadOnlyList<ActResponse>>> handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ListActsQuery(), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Crée un acte (<c>createAct</c>).</summary>
    [HttpPost]
    [Idempotent]
    [Authorize(Policy = Policies.ManageActs)]
    [ProducesResponseType(typeof(ActResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(
        [FromServices] ICommandHandler<CreateActCommand, Result<ActResponse>> handler,
        [FromBody] ActRequest request,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new CreateActCommand(request.ProfessionalId, request.Label ?? string.Empty, request.DurationMinutes, request.FeeXof, request.DepositXof, request.CmuCovered, request.OnlineBooking),
            cancellationToken);
        if (result.IsFailure)
            return result.Error.ToObjectResult();

        var version = HttpContext.GetRequestedApiVersion()?.ToString() ?? "1.0";
        return Created($"/api/v{version}/acts/{result.Value.Id}", result.Value);
    }

    /// <summary>Modifie un acte (<c>updateAct</c>).</summary>
    [HttpPut("{actId:guid}")]
    [Authorize(Policy = Policies.ManageActs)]
    [ProducesResponseType(typeof(ActResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(
        [FromServices] ICommandHandler<UpdateActCommand, Result<ActResponse>> handler,
        Guid actId,
        [FromBody] ActRequest request,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new UpdateActCommand(actId, request.ProfessionalId, request.Label ?? string.Empty, request.DurationMinutes, request.FeeXof, request.DepositXof, request.CmuCovered, request.OnlineBooking),
            cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }
}
