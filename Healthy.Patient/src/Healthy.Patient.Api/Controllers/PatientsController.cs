using Asp.Versioning;
using Healthy.Patient.Api.Filters;
using Healthy.Patient.Application.Commands.CreatePatient;
using Healthy.Patient.Application.Commands.DeletePatient;
using Healthy.Patient.Application.Commands.UpdateLastActivityDate;
using Healthy.Patient.Application.Commands.UpdatePatient;
using Healthy.Patient.Application.DTOs;
using Healthy.Patient.Application.Queries.GetPatientById;
using Healthy.Patient.Application.Queries.GetPatients;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Patient.Api.Controllers;

/// <summary>
/// Contrôleur de gestion des patients.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/[controller]")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize(Policy = Policies.RequireReceptionistOrAbove)]
[ServiceFilter(typeof(LegacyStaffSystemAccessFilter))]
public sealed class PatientsController : ControllerBase
{
    /// <summary>
    /// Obtient un patient par son identifiant.
    /// </summary>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(PatientResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(
        [FromServices] IQueryHandler<GetPatientByIdQuery, Result<PatientResponse>> handler,
        Guid id,
        CancellationToken cancellationToken)
    {
        var query = new GetPatientByIdQuery(id);
        var result = await handler.HandleAsync(query, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return Ok(result.Value);
    }

    /// <summary>
    /// Obtient une liste paginée de patients, avec une recherche facultative.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<PatientResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetList(
        [FromServices] IQueryHandler<GetPatientsQuery, Result<PagedResult<PatientResponse>>> handler,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new GetPatientsQuery(search, page, pageSize);
        var result = await handler.HandleAsync(query, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return Ok(result.Value);
    }

    /// <summary>
    /// Crée un patient.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(PatientResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromServices] ICommandHandler<CreatePatientCommand, Result<PatientResponse>> handler,
        [FromBody] CreatePatientRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreatePatientCommand(
            request.FirstName,
            request.LastName,
            request.DateOfBirth,
            request.Email,
            request.PhoneNumber);

        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value.Id },
            result.Value);
    }

    /// <summary>
    /// Met à jour un patient existant.
    /// </summary>
    [HttpPut("{id}")]
    [ProducesResponseType(typeof(PatientResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(
        [FromServices] ICommandHandler<UpdatePatientCommand, Result<PatientResponse>> handler,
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

        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return Ok(result.Value);
    }

    /// <summary>
    /// Met à jour la date de dernière activité d'un patient.
    /// </summary>
    [HttpPatch("{id}/last-activity")]
    [ProducesResponseType(typeof(PatientResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateLastActivityDate(
        [FromServices] ICommandHandler<UpdateLastActivityDateCommand, Result<PatientResponse>> handler,
        Guid id,
        CancellationToken cancellationToken)
    {
        var command = new UpdateLastActivityDateCommand(id);
        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return Ok(result.Value);
    }

    /// <summary>
    /// Supprime un patient (suppression logique).
    /// </summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(
        [FromServices] ICommandHandler<DeletePatientCommand, Result> handler,
        Guid id,
        CancellationToken cancellationToken)
    {
        var command = new DeletePatientCommand(id);
        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return NoContent();
    }

}
