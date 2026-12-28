using Asp.Versioning;
using Healthy.Appointment.Api.Contracts;
using Healthy.Appointment.Application.Commands.BookAppointment;
using Healthy.Appointment.Application.Commands.CancelAppointment;
using Healthy.Appointment.Application.Commands.RescheduleAppointment;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Queries.GetAppointment;
using Healthy.Appointment.Application.Queries.ListMyAppointments;
using Healthy.Appointment.Domain.Booking;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Healthy.Shared.Web.Idempotency;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Appointment.Api.Controllers;

/// <summary>Rendez-vous (<c>x-service: Appointment</c>, itération 16) : réservation (POL-150), lecture (POL-120, POL-151), annulation et déplacement (POL-152). Les droits fins sont dans les gestionnaires (ABAC).</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/appointments")]
public sealed class AppointmentsController : ControllerBase
{
    /// <summary>Réserve un créneau (<c>bookAppointment</c>) ; <c>201</c>.</summary>
    [HttpPost]
    [Idempotent]
    [Authorize(Policy = Policies.BookAppointment)]
    [ProducesResponseType(typeof(AppointmentResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Book(
        [FromServices] ICommandHandler<BookAppointmentCommand, Result<AppointmentResponse>> handler,
        [FromBody] BookingRequest request,
        CancellationToken cancellationToken)
    {
        var command = new BookAppointmentCommand(
            request.ProfessionalId ?? Guid.Empty, request.SiteId ?? Guid.Empty, request.ActId ?? Guid.Empty, request.Start ?? default, request.SlotId ?? Guid.Empty,
            request.PatientId, request.Type, request.PaymentMode ?? string.Empty, request.WaitlistOfferId);
        var result = await handler.HandleAsync(command, cancellationToken);
        if (result.IsFailure)
            return result.Error.ToObjectResult();

        var version = HttpContext.GetRequestedApiVersion()?.ToString() ?? "1.0";
        return Created($"/api/v{version}/appointments/{result.Value.Id}", result.Value);
    }

    /// <summary>Mes rendez-vous et ceux de mes proches (<c>listMyAppointments</c>).</summary>
    [HttpGet("mine")]
    [Authorize(Policy = Policies.PatientSelf)]
    [ProducesResponseType(typeof(PagedAppointmentsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListMine(
        [FromServices] IQueryHandler<ListMyAppointmentsQuery, Result<PagedAppointmentsResponse>> handler,
        [FromQuery] string? scope,
        [FromQuery] Guid? patientId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await handler.HandleAsync(new ListMyAppointmentsQuery(scope, patientId, page, pageSize), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Consulte un rendez-vous (<c>getAppointment</c>).</summary>
    [HttpGet("{appointmentId:guid}")]
    [Authorize(Policy = Policies.ReadAppointment)]
    [ProducesResponseType(typeof(AppointmentResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(
        [FromServices] IQueryHandler<GetAppointmentQuery, Result<AppointmentResponse>> handler,
        Guid appointmentId,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetAppointmentQuery(appointmentId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Annule un rendez-vous (<c>cancelAppointment</c>) ; le motif libre est conservé avec le rendez-vous et jamais publié (V11).</summary>
    [HttpPost("{appointmentId:guid}/cancel")]
    [Authorize(Policy = Policies.ChangeAppointment)]
    [ProducesResponseType(typeof(AppointmentResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Cancel(
        [FromServices] ICommandHandler<CancelAppointmentCommand, Result<AppointmentResponse>> handler,
        Guid appointmentId,
        [FromBody] CancellationRequest? request,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new CancelAppointmentCommand(appointmentId, request?.Reason), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Déplace un rendez-vous (<c>rescheduleAppointment</c>) ; même praticien, même acte, site du même établissement.</summary>
    [HttpPost("{appointmentId:guid}/reschedule")]
    [Idempotent]
    [Authorize(Policy = Policies.ChangeAppointment)]
    [ProducesResponseType(typeof(AppointmentResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Reschedule(
        [FromServices] ICommandHandler<RescheduleAppointmentCommand, Result<AppointmentResponse>> handler,
        Guid appointmentId,
        [FromBody] RescheduleRequest request,
        CancellationToken cancellationToken)
    {
        if (request.NewSlot is not { } slot)
            return BookingErrors.InvalidSlot("The newSlot field is required.").ToObjectResult();

        var command = new RescheduleAppointmentCommand(
            appointmentId, slot.ProfessionalId ?? Guid.Empty, slot.SiteId ?? Guid.Empty, slot.ActId ?? Guid.Empty, slot.Start ?? default, slot.SlotId ?? Guid.Empty);
        var result = await handler.HandleAsync(command, cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }
}
