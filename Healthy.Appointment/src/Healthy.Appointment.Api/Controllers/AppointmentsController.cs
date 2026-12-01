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
/// Contrôleur de gestion des rendez-vous.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/[controller]")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize(Policy = Policies.RequireReceptionistOrAbove)]
public sealed class AppointmentsController : ControllerBase
{
    /// <summary>
    /// Obtient un rendez-vous par son identifiant.
    /// </summary>
    /// <param name="handler">Handler de la requête d'obtention d'un rendez-vous par son identifiant, injecté par <c>[FromServices]</c>.</param>
    /// <param name="id">Identifiant du rendez-vous.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    /// <returns>Le rendez-vous, s'il existe.</returns>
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
    /// Obtient tous les rendez-vous d'un patient.
    /// </summary>
    /// <param name="handler">Handler de la requête d'obtention des rendez-vous d'un patient, injecté par <c>[FromServices]</c>.</param>
    /// <param name="patientId">Identifiant du patient.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    /// <returns>La liste des rendez-vous du patient.</returns>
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
    /// Obtient tous les rendez-vous d'un membre du personnel.
    /// </summary>
    /// <param name="handler">Handler de la requête d'obtention des rendez-vous d'un membre du personnel, injecté par <c>[FromServices]</c>.</param>
    /// <param name="staffId">Identifiant du membre du personnel.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    /// <returns>La liste des rendez-vous du membre du personnel.</returns>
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
    /// Obtient les rendez-vous d'une plage de dates, avec des filtres facultatifs.
    /// </summary>
    /// <param name="handler">Handler de la requête d'obtention des rendez-vous d'une plage de dates, injecté par <c>[FromServices]</c>.</param>
    /// <param name="startDate">Début de la plage de dates.</param>
    /// <param name="endDate">Fin de la plage de dates.</param>
    /// <param name="patientId">Filtre facultatif sur l'identifiant du patient.</param>
    /// <param name="staffId">Filtre facultatif sur l'identifiant du membre du personnel.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    /// <returns>La liste des rendez-vous de la plage de dates.</returns>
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
    /// Crée un rendez-vous.
    /// </summary>
    /// <param name="handler">Handler de la commande de création d'un rendez-vous, injecté par <c>[FromServices]</c>.</param>
    /// <param name="request">Requête de création du rendez-vous.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    /// <returns>Le rendez-vous créé.</returns>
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
    /// Confirme un rendez-vous.
    /// </summary>
    /// <param name="handler">Handler de la commande de confirmation d'un rendez-vous, injecté par <c>[FromServices]</c>.</param>
    /// <param name="id">Identifiant du rendez-vous.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    /// <returns>Aucun contenu en cas de succès.</returns>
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
    /// Annule un rendez-vous.
    /// </summary>
    /// <param name="handler">Handler de la commande d'annulation d'un rendez-vous, injecté par <c>[FromServices]</c>.</param>
    /// <param name="id">Identifiant du rendez-vous.</param>
    /// <param name="request">Requête d'annulation, portant le motif.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    /// <returns>Aucun contenu en cas de succès.</returns>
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
    /// Reporte un rendez-vous.
    /// </summary>
    /// <param name="handler">Handler de la commande de report d'un rendez-vous, injecté par <c>[FromServices]</c>.</param>
    /// <param name="id">Identifiant du rendez-vous.</param>
    /// <param name="request">Requête de report, portant le nouveau créneau.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    /// <returns>Le rendez-vous mis à jour.</returns>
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
    /// Met à jour les notes d'un rendez-vous.
    /// </summary>
    /// <param name="handler">Handler de la commande de mise à jour des notes d'un rendez-vous, injecté par <c>[FromServices]</c>.</param>
    /// <param name="id">Identifiant du rendez-vous.</param>
    /// <param name="request">Requête de mise à jour des notes.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    /// <returns>Aucun contenu en cas de succès.</returns>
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
    /// Marque un rendez-vous comme terminé.
    /// </summary>
    /// <param name="handler">Handler de la commande de clôture d'un rendez-vous, injecté par <c>[FromServices]</c>.</param>
    /// <param name="id">Identifiant du rendez-vous.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    /// <returns>Aucun contenu en cas de succès.</returns>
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
    /// Marque un rendez-vous comme absence du patient (no-show).
    /// </summary>
    /// <param name="handler">Handler de la commande de déclaration d'absence, injecté par <c>[FromServices]</c>.</param>
    /// <param name="id">Identifiant du rendez-vous.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    /// <returns>Aucun contenu en cas de succès.</returns>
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
