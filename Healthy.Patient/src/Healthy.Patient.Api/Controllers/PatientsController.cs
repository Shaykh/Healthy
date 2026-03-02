using Asp.Versioning;
using Healthy.Patient.Application.Commands.CreatePatient;
using Healthy.Patient.Application.Commands.DeletePatient;
using Healthy.Patient.Application.Commands.UpdateLastActivityDate;
using Healthy.Patient.Application.Commands.UpdatePatient;
using Healthy.Patient.Application.DTOs;
using Healthy.Patient.Application.Queries.GetPatientById;
using Healthy.Patient.Application.Queries.GetPatients;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Patient.Api.Controllers;

/// <summary>
/// Controller for managing patients.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/[controller]")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize(Policy = Policies.RequireReceptionistOrAbove)]
public sealed class PatientsController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// Gets a patient by ID.
    /// </summary>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(PatientResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var query = new GetPatientByIdQuery(id);
        var result = await mediator.Send(query, cancellationToken);

        if (result.IsFailure)
            return MapErrorToStatusCode(result.Error);

        return Ok(result.Value);
    }

    /// <summary>
    /// Gets a paginated list of patients with optional search.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<PatientResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetList(
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new GetPatientsQuery(search, page, pageSize);
        var result = await mediator.Send(query, cancellationToken);

        if (result.IsFailure)
            return MapErrorToStatusCode(result.Error);

        return Ok(result.Value);
    }

    /// <summary>
    /// Creates a new patient.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(PatientResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromBody] CreatePatientRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreatePatientCommand(
            request.FirstName,
            request.LastName,
            request.DateOfBirth,
            request.Email,
            request.PhoneNumber);

        var result = await mediator.Send(command, cancellationToken);

        if (result.IsFailure)
            return MapErrorToStatusCode(result.Error);

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value.Id },
            result.Value);
    }

    /// <summary>
    /// Updates an existing patient.
    /// </summary>
    [HttpPut("{id}")]
    [ProducesResponseType(typeof(PatientResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdatePatientRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UpdatePatientCommand(
            id,
            request.FirstName,
            request.LastName,
            request.DateOfBirth,
            request.Email,
            request.PhoneNumber);

        var result = await mediator.Send(command, cancellationToken);

        if (result.IsFailure)
            return MapErrorToStatusCode(result.Error);

        return Ok(result.Value);
    }

    /// <summary>
    /// Updates a patient's last activity date.
    /// </summary>
    [HttpPatch("{id}/last-activity")]
    [ProducesResponseType(typeof(PatientResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateLastActivityDate(Guid id, CancellationToken cancellationToken)
    {
        var command = new UpdateLastActivityDateCommand(id);
        var result = await mediator.Send(command, cancellationToken);

        if (result.IsFailure)
            return MapErrorToStatusCode(result.Error);

        return Ok(result.Value);
    }

    /// <summary>
    /// Deletes a patient (soft delete).
    /// </summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var command = new DeletePatientCommand(id);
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
