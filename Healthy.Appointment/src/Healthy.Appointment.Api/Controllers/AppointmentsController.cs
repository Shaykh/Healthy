using Asp.Versioning;
using Healthy.Appointment.Application.Commands.CancelAppointment;
using Healthy.Appointment.Application.Commands.CompleteAppointment;
using Healthy.Appointment.Application.Commands.ConfirmAppointment;
using Healthy.Appointment.Application.Commands.CreateAppointment;
using Healthy.Appointment.Application.Commands.MarkAppointmentAsNoShow;
using Healthy.Appointment.Application.Commands.RescheduleAppointment;
using Healthy.Appointment.Application.Commands.UpdateAppointmentNotes;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Queries.GetAppointmentById;
using Healthy.Appointment.Application.Queries.GetAppointmentsByDateRange;
using Healthy.Appointment.Application.Queries.GetAppointmentsByPatientId;
using Healthy.Appointment.Application.Queries.GetAppointmentsByStaffId;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Appointment.Api.Controllers;

/// <summary>
/// Controller for managing appointments.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/[controller]")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize(Policy = Policies.RequireReceptionistOrAbove)]
public sealed class AppointmentsController : ControllerBase
{
    /// <summary>
    /// Gets an appointment by ID.
    /// </summary>
    /// <param name="id">The appointment ID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The appointment if found.</returns>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(AppointmentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(
        [FromServices] IQueryHandler<GetAppointmentByIdQuery, Result<AppointmentResponse>> handler,
        Guid id,
        CancellationToken cancellationToken)
    {
        var query = new GetAppointmentByIdQuery(id);
        var result = await handler.HandleAsync(query, cancellationToken);

        if (result.IsFailure)
        {
            return result.Error.ToObjectResult();
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Gets all appointments for a specific patient.
    /// </summary>
    /// <param name="patientId">The patient ID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of appointments for the patient.</returns>
    [HttpGet("patient/{patientId}")]
    [ProducesResponseType(typeof(IEnumerable<AppointmentResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetByPatientId(
        [FromServices] IQueryHandler<GetAppointmentsByPatientIdQuery, Result<IEnumerable<AppointmentResponse>>> handler,
        Guid patientId,
        CancellationToken cancellationToken)
    {
        var query = new GetAppointmentsByPatientIdQuery(patientId);
        var result = await handler.HandleAsync(query, cancellationToken);

        if (result.IsFailure)
        {
            return result.Error.ToObjectResult();
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Gets all appointments for a specific staff member.
    /// </summary>
    /// <param name="staffId">The staff ID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of appointments for the staff member.</returns>
    [HttpGet("staff/{staffId}")]
    [ProducesResponseType(typeof(IEnumerable<AppointmentResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetByStaffId(
        [FromServices] IQueryHandler<GetAppointmentsByStaffIdQuery, Result<IEnumerable<AppointmentResponse>>> handler,
        Guid staffId,
        CancellationToken cancellationToken)
    {
        var query = new GetAppointmentsByStaffIdQuery(staffId);
        var result = await handler.HandleAsync(query, cancellationToken);

        if (result.IsFailure)
        {
            return result.Error.ToObjectResult();
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Gets appointments within a date range with optional filters.
    /// </summary>
    /// <param name="startDate">Start date of the range.</param>
    /// <param name="endDate">End date of the range.</param>
    /// <param name="patientId">Optional patient ID filter.</param>
    /// <param name="staffId">Optional staff ID filter.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of appointments in the date range.</returns>
    [HttpGet("date-range")]
    [ProducesResponseType(typeof(IEnumerable<AppointmentResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetByDateRange(
        [FromServices] IQueryHandler<GetAppointmentsByDateRangeQuery, Result<IEnumerable<AppointmentResponse>>> handler,
        [FromQuery] DateTime startDate,
        [FromQuery] DateTime endDate,
        [FromQuery] Guid? patientId = null,
        [FromQuery] Guid? staffId = null,
        CancellationToken cancellationToken = default)
    {
        var query = new GetAppointmentsByDateRangeQuery(startDate, endDate, patientId, staffId);
        var result = await handler.HandleAsync(query, cancellationToken);

        if (result.IsFailure)
        {
            return result.Error.ToObjectResult();
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Creates a new appointment.
    /// </summary>
    /// <param name="request">The appointment creation request.</param>
    /// <param name="staffCode">The staff code for code generation.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The created appointment.</returns>
    [HttpPost]
    [ProducesResponseType(typeof(AppointmentResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromServices] ICommandHandler<CreateAppointmentCommand, Result<AppointmentResponse>> handler,
        [FromBody] CreateAppointmentRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateAppointmentCommand(
            request.PatientId,
            request.StaffId,
            request.StaffCode,
            request.StartTime,
            request.EndTime,
            request.Notes);

        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
        {
            return result.Error.ToObjectResult();
        }

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value.Id },
            result.Value);
    }

    /// <summary>
    /// Confirms an appointment.
    /// </summary>
    /// <param name="id">The appointment ID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>No content on success.</returns>
    [HttpPost("{id}/confirm")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Confirm(
        [FromServices] ICommandHandler<ConfirmAppointmentCommand, Result> handler,
        Guid id,
        CancellationToken cancellationToken)
    {
        var command = new ConfirmAppointmentCommand(id);
        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
        {
            return result.Error.ToObjectResult();
        }

        return NoContent();
    }

    /// <summary>
    /// Cancels an appointment.
    /// </summary>
    /// <param name="id">The appointment ID.</param>
    /// <param name="reason">The cancellation reason.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>No content on success.</returns>
    [HttpPost("{id}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Cancel(
        [FromServices] ICommandHandler<CancelAppointmentCommand, Result> handler,
        Guid id,
        [FromBody] CancelAppointmentRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CancelAppointmentCommand(id, request.Reason);
        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
        {
            return result.Error.ToObjectResult();
        }

        return NoContent();
    }

    /// <summary>
    /// Reschedules an appointment.
    /// </summary>
    /// <param name="id">The appointment ID.</param>
    /// <param name="request">The reschedule request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The updated appointment.</returns>
    [HttpPut("{id}/reschedule")]
    [ProducesResponseType(typeof(AppointmentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Reschedule(
        [FromServices] ICommandHandler<RescheduleAppointmentCommand, Result<AppointmentResponse>> handler,
        Guid id,
        [FromBody] RescheduleAppointmentRequest request,
        CancellationToken cancellationToken)
    {
        var command = new RescheduleAppointmentCommand(id, request.NewStartTime, request.NewEndTime);
        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
        {
            return result.Error.ToObjectResult();
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Updates appointment notes.
    /// </summary>
    /// <param name="id">The appointment ID.</param>
    /// <param name="request">The update notes request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>No content on success.</returns>
    [HttpPut("{id}/notes")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateNotes(
        [FromServices] ICommandHandler<UpdateAppointmentNotesCommand, Result> handler,
        Guid id,
        [FromBody] UpdateAppointmentNotesRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UpdateAppointmentNotesCommand(id, request.Notes);
        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
        {
            return result.Error.ToObjectResult();
        }

        return NoContent();
    }

    /// <summary>
    /// Marks an appointment as completed.
    /// </summary>
    /// <param name="id">The appointment ID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>No content on success.</returns>
    [HttpPost("{id}/complete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Complete(
        [FromServices] ICommandHandler<CompleteAppointmentCommand, Result> handler,
        Guid id,
        CancellationToken cancellationToken)
    {
        var command = new CompleteAppointmentCommand(id);
        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
        {
            return result.Error.ToObjectResult();
        }

        return NoContent();
    }

    /// <summary>
    /// Marks an appointment as no-show.
    /// </summary>
    /// <param name="id">The appointment ID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>No content on success.</returns>
    [HttpPost("{id}/no-show")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> MarkAsNoShow(
        [FromServices] ICommandHandler<MarkAppointmentAsNoShowCommand, Result> handler,
        Guid id,
        CancellationToken cancellationToken)
    {
        var command = new MarkAppointmentAsNoShowCommand(id);
        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
        {
            return result.Error.ToObjectResult();
        }

        return NoContent();
    }

}
