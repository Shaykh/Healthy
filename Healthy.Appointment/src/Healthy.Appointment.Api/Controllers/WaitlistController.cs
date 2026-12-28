using Asp.Versioning;
using Healthy.Appointment.Api.Contracts;
using Healthy.Appointment.Application.Commands.JoinWaitlist;
using Healthy.Appointment.Application.Commands.LeaveWaitlist;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Queries.GetWaitlistOffer;
using Healthy.Appointment.Application.Queries.ListMyWaitlistEntries;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Healthy.Shared.Web.Idempotency;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Appointment.Api.Controllers;

/// <summary>Liste d'attente (<c>x-service: Appointment</c>, itération 16, D12) : inscription, lecture, sortie et offre de créneau libéré.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/waitlist")]
public sealed class WaitlistController : ControllerBase
{
    /// <summary>S'inscrit à la liste d'attente d'un praticien (<c>joinWaitlist</c>) ; <c>201</c>.</summary>
    [HttpPost]
    [Idempotent]
    [Authorize(Policy = Policies.BookAppointment)]
    [ProducesResponseType(typeof(WaitlistEntryResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Join(
        [FromServices] ICommandHandler<JoinWaitlistCommand, Result<WaitlistEntryResponse>> handler,
        [FromBody] WaitlistRequest request,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new JoinWaitlistCommand(request.ProfessionalId ?? Guid.Empty, request.PatientId, request.WantedFrom, request.WantedTo), cancellationToken);
        if (result.IsFailure)
            return result.Error.ToObjectResult();

        var version = HttpContext.GetRequestedApiVersion()?.ToString() ?? "1.0";
        return Created($"/api/v{version}/waitlist/{result.Value.Id}", result.Value);
    }

    /// <summary>Mes inscriptions actives et celles de mes proches (<c>listMyWaitlistEntries</c>).</summary>
    [HttpGet("mine")]
    [Authorize(Policy = Policies.PatientSelf)]
    [ProducesResponseType(typeof(IReadOnlyList<WaitlistEntryResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListMine(
        [FromServices] IQueryHandler<ListMyWaitlistEntriesQuery, Result<IReadOnlyList<WaitlistEntryResponse>>> handler,
        [FromQuery] Guid? patientId,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ListMyWaitlistEntriesQuery(patientId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Quitte la liste d'attente (<c>leaveWaitlist</c>) ; <c>204</c>.</summary>
    [HttpDelete("{entryId:guid}")]
    [Authorize(Policy = Policies.BookAppointment)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Leave(
        [FromServices] ICommandHandler<LeaveWaitlistCommand, Result> handler,
        Guid entryId,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new LeaveWaitlistCommand(entryId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : NoContent();
    }

    /// <summary>Lit une offre de créneau libéré (<c>getWaitlistOffer</c>).</summary>
    [HttpGet("offers/{offerId:guid}")]
    [Authorize(Policy = Policies.BookAppointment)]
    [ProducesResponseType(typeof(WaitlistOfferResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOffer(
        [FromServices] IQueryHandler<GetWaitlistOfferQuery, Result<WaitlistOfferResponse>> handler,
        Guid offerId,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetWaitlistOfferQuery(offerId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }
}
