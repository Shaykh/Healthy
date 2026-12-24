using System.Globalization;
using Asp.Versioning;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Queries.GetBookingConditions;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Appointment.Api.Controllers;

/// <summary>Conditions de réservation (<c>x-service: Appointment</c>, POL-100, anonyme, limitée en débit par la Gateway, RG-036) : lues avant de réserver.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/booking-conditions")]
public sealed class BookingConditionsController : ControllerBase
{
    /// <summary>Lit le tarif, l'acompte, les modes de paiement et le délai d'annulation gratuite (<c>getBookingConditions</c>) ; un paramètre absent ou mal formé donne <c>400</c> <c>appointment.invalid_slot_query</c>.</summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(BookingConditionsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(
        [FromServices] IQueryHandler<GetBookingConditionsQuery, Result<BookingConditionsResponse>> handler,
        [FromQuery] string? professionalId,
        [FromQuery] string? siteId,
        [FromQuery] string? actId,
        CancellationToken cancellationToken)
    {
        if (!TryGuid(professionalId, out var professional) || !TryGuid(siteId, out var site) || !TryGuid(actId, out var act))
            return AgendaErrors.InvalidSlotQuery("A query parameter is malformed.").ToObjectResult();

        var result = await handler.HandleAsync(new GetBookingConditionsQuery(professional, site, act), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    private static bool TryGuid(string? value, out Guid? parsed)
    {
        parsed = null;
        if (string.IsNullOrWhiteSpace(value))
            return true;

        if (!Guid.TryParse(value, CultureInfo.InvariantCulture, out var guid))
            return false;

        parsed = guid;
        return true;
    }
}
