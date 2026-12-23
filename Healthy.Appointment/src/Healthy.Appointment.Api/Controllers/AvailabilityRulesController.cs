using Asp.Versioning;
using Healthy.Appointment.Api.Contracts;
using Healthy.Appointment.Application.Commands.CreateAvailabilityRule;
using Healthy.Appointment.Application.Commands.DeleteAvailabilityRule;
using Healthy.Appointment.Application.Commands.UpdateAvailabilityRule;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Queries.ListAvailabilityRules;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Healthy.Shared.Web.Idempotency;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Appointment.Api.Controllers;

/// <summary>
/// Plages de disponibilité (<c>x-service: Appointment</c>, tag Agenda, POL-154) : lecture, création, modification et suppression. Les droits de l'agenda (<c>own-agenda</c>) sont
/// contrôlés par les handlers (D7).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/availability-rules")]
[Authorize(Policy = Policies.ManageAvailability)]
public sealed class AvailabilityRulesController : ControllerBase
{
    /// <summary>Liste les plages de l'établissement actif (<c>listAvailabilityRules</c>), filtrables par praticien et par site.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<AvailabilityRuleResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromServices] IQueryHandler<ListAvailabilityRulesQuery, Result<IReadOnlyList<AvailabilityRuleResponse>>> handler,
        [FromQuery] Guid? professionalId,
        [FromQuery] Guid? siteId,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ListAvailabilityRulesQuery(professionalId, siteId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Crée une plage (<c>createAvailabilityRule</c>) ; <c>201</c>.</summary>
    [HttpPost]
    [Idempotent]
    [ProducesResponseType(typeof(AvailabilityRuleResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(
        [FromServices] ICommandHandler<CreateAvailabilityRuleCommand, Result<AvailabilityRuleResponse>> handler,
        [FromBody] AvailabilityRuleRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateAvailabilityRuleCommand(
            request.ProfessionalId ?? Guid.Empty, request.SiteId ?? Guid.Empty, request.Weekday ?? 0, request.StartTime, request.EndTime,
            request.ActIds, request.OnlineBooking ?? true, request.ValidFrom, request.ValidTo);
        var result = await handler.HandleAsync(command, cancellationToken);
        if (result.IsFailure)
            return result.Error.ToObjectResult();

        var version = HttpContext.GetRequestedApiVersion()?.ToString() ?? "1.0";
        return Created($"/api/v{version}/availability-rules/{result.Value.Id}", result.Value);
    }

    /// <summary>Modifie une plage (<c>updateAvailabilityRule</c>).</summary>
    [HttpPut("{ruleId:guid}")]
    [ProducesResponseType(typeof(AvailabilityRuleResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(
        [FromServices] ICommandHandler<UpdateAvailabilityRuleCommand, Result<AvailabilityRuleResponse>> handler,
        Guid ruleId,
        [FromBody] AvailabilityRuleRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UpdateAvailabilityRuleCommand(
            ruleId, request.ProfessionalId ?? Guid.Empty, request.SiteId ?? Guid.Empty, request.Weekday ?? 0, request.StartTime, request.EndTime,
            request.ActIds, request.OnlineBooking ?? true, request.ValidFrom, request.ValidTo);
        var result = await handler.HandleAsync(command, cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Supprime une plage (<c>deleteAvailabilityRule</c>) ; <c>204</c>.</summary>
    [HttpDelete("{ruleId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(
        [FromServices] ICommandHandler<DeleteAvailabilityRuleCommand, Result> handler,
        Guid ruleId,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new DeleteAvailabilityRuleCommand(ruleId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : NoContent();
    }
}
