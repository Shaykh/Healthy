using Asp.Versioning;
using Healthy.MedicalRecords.Application.Commands.CreateMedicalRecord;
using Healthy.MedicalRecords.Application.Commands.DeleteMedicalRecord;
using Healthy.MedicalRecords.Application.Commands.UpdateMedicalRecord;
using Healthy.MedicalRecords.Application.DTOs;
using Healthy.MedicalRecords.Application.Queries.GetMedicalRecordById;
using Healthy.MedicalRecords.Application.Queries.GetMedicalRecordsByPatientId;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.MedicalRecords.Api.Controllers;

/// <summary>
/// Controller for managing medical records (diagnoses, treatments, notes) for patients.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/[controller]")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize(Policy = Policies.RequireMedicalRecords)]
public sealed class MedicalRecordsController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// Gets a medical record by ID.
    /// </summary>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(MedicalRecordResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var query = new GetMedicalRecordByIdQuery(id);
        var result = await mediator.Send(query, cancellationToken);

        if (result.IsFailure)
            return MapErrorToStatusCode(result.Error);

        return Ok(result.Value);
    }

    /// <summary>
    /// Gets a paginated list of medical records for a patient, with optional record type filter.
    /// </summary>
    [HttpGet("patient/{patientId}")]
    [ProducesResponseType(typeof(PagedResult<MedicalRecordResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetByPatientId(
        Guid patientId,
        [FromQuery] string? recordType = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new GetMedicalRecordsByPatientIdQuery(patientId, recordType, page, pageSize);
        var result = await mediator.Send(query, cancellationToken);

        if (result.IsFailure)
            return MapErrorToStatusCode(result.Error);

        return Ok(result.Value);
    }

    /// <summary>
    /// Creates a new medical record.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(MedicalRecordResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(
        [FromBody] CreateMedicalRecordRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateMedicalRecordCommand(
            request.PatientId,
            request.RecordType,
            request.Title,
            request.Content,
            request.RecordDate);

        var result = await mediator.Send(command, cancellationToken);

        if (result.IsFailure)
            return MapErrorToStatusCode(result.Error);

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value.Id },
            result.Value);
    }

    /// <summary>
    /// Updates an existing medical record.
    /// </summary>
    [HttpPut("{id}")]
    [ProducesResponseType(typeof(MedicalRecordResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateMedicalRecordRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UpdateMedicalRecordCommand(id, request.Title, request.Content, request.RecordDate);

        var result = await mediator.Send(command, cancellationToken);

        if (result.IsFailure)
            return MapErrorToStatusCode(result.Error);

        return Ok(result.Value);
    }

    /// <summary>
    /// Deletes a medical record (soft delete).
    /// </summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var command = new DeleteMedicalRecordCommand(id);
        var result = await mediator.Send(command, cancellationToken);

        if (result.IsFailure)
            return MapErrorToStatusCode(result.Error);

        return NoContent();
    }

    private ObjectResult MapErrorToStatusCode(Error error)
    {
        return error.Code switch
        {
            "NotFound" => NotFound(new { error.Code, error.Message }),
            "Conflict" => Conflict(new { error.Code, error.Message }),
            "Validation" => BadRequest(new { error.Code, error.Message }),
            "InvalidOperation" => BadRequest(new { error.Code, error.Message }),
            _ => StatusCode(500, new { error.Code, error.Message })
        };
    }
}
