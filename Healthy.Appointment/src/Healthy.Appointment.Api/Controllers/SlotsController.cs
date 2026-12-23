using System.Globalization;
using Asp.Versioning;
using Healthy.Appointment.Api.Contracts;
using Healthy.Appointment.Application.Commands.BlockSlots;
using Healthy.Appointment.Application.Commands.UnblockSlots;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Queries.ListAvailableSlots;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Healthy.Shared.Web.Idempotency;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Appointment.Api.Controllers;

/// <summary>
/// Créneaux et blocages (<c>x-service: Appointment</c>) : créneaux libres publics (POL-100, anonyme, US-030) ; blocage et levée de blocage (POL-154, tag Agenda, US-040).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/slots")]
public sealed class SlotsController : ControllerBase
{
    /// <summary>
    /// Liste les créneaux libres d'un praticien pour un acte (<c>listAvailableSlots</c>). Les paramètres sont liés en chaîne : un paramètre absent ou mal formé donne
    /// <c>400</c> <c>appointment.invalid_slot_query</c> (et non l'erreur de liaison générique).
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<SlotResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromServices] IQueryHandler<ListAvailableSlotsQuery, Result<IReadOnlyList<SlotResponse>>> handler,
        [FromQuery] string? professionalId,
        [FromQuery] string? actId,
        [FromQuery] string? siteId,
        [FromQuery] string? from,
        [FromQuery] string? to,
        CancellationToken cancellationToken)
    {
        if (!TryGuid(professionalId, out var professional) || !TryGuid(actId, out var act) || !TryGuid(siteId, out var site)
            || !TryInstant(from, out var start) || !TryInstant(to, out var end))
            return AgendaErrors.InvalidSlotQuery("A query parameter is malformed.").ToObjectResult();

        var result = await handler.HandleAsync(new ListAvailableSlotsQuery(professional, act, site, start, end), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Bloque une période d'un praticien (<c>blockSlots</c>) ; <c>201</c>.</summary>
    [HttpPost("block")]
    [Idempotent]
    [Authorize(Policy = Policies.ManageAvailability)]
    [ProducesResponseType(typeof(BlockResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Block(
        [FromServices] ICommandHandler<BlockSlotsCommand, Result<BlockResponse>> handler,
        [FromBody] BlockRequest request,
        CancellationToken cancellationToken)
    {
        if (request.From is not { } from || request.To is not { } to)
            return AgendaErrors.InvalidBlock("The from and to instants are required.").ToObjectResult();

        var result = await handler.HandleAsync(new BlockSlotsCommand(request.ProfessionalId ?? Guid.Empty, from, to, request.Reason), cancellationToken);
        if (result.IsFailure)
            return result.Error.ToObjectResult();

        var version = HttpContext.GetRequestedApiVersion()?.ToString() ?? "1.0";
        return Created($"/api/v{version}/slots/block/{result.Value.Id}", result.Value);
    }

    /// <summary>Lève un blocage (<c>unblockSlots</c>) ; <c>204</c>.</summary>
    [HttpDelete("block/{blockId:guid}")]
    [Authorize(Policy = Policies.ManageAvailability)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Unblock(
        [FromServices] ICommandHandler<UnblockSlotsCommand, Result> handler,
        Guid blockId,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new UnblockSlotsCommand(blockId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : NoContent();
    }

    private static bool TryGuid(string? value, out Guid? parsed)
    {
        parsed = null;
        if (string.IsNullOrWhiteSpace(value))
            return true;

        if (!Guid.TryParse(value, out var guid))
            return false;

        parsed = guid;
        return true;
    }

    private static bool TryInstant(string? value, out DateTime? parsed)
    {
        parsed = null;
        if (string.IsNullOrWhiteSpace(value))
            return true;

        if (!DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var instant))
            return false;

        parsed = instant.UtcDateTime;
        return true;
    }
}
