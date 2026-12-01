using Asp.Versioning;
using Healthy.MedicalRecords.Application.Commands.CreateMedicalRecord;
using Healthy.MedicalRecords.Application.Commands.DeleteMedicalRecord;
using Healthy.MedicalRecords.Application.Commands.UpdateMedicalRecord;
using Healthy.MedicalRecords.Application.DTOs;
using Healthy.MedicalRecords.Application.Queries.GetMedicalRecordById;
using Healthy.MedicalRecords.Application.Queries.GetMedicalRecordsByPatientId;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.MedicalRecords.Api.Controllers;

/// <summary>
/// Contrôleur de gestion des dossiers médicaux des patients (diagnostics, traitements, notes).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/[controller]")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize(Policy = Policies.RequireMedicalRecords)]
public sealed class MedicalRecordsController : ControllerBase
{
    /// <summary>
    /// Obtient un dossier médical par son identifiant.
    /// </summary>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(MedicalRecordResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(
        [FromServices] IQueryHandler<GetMedicalRecordByIdQuery, Result<MedicalRecordResponse>> handler,
        Guid id,
        CancellationToken cancellationToken)
    {
        var query = new GetMedicalRecordByIdQuery(id);
        var result = await handler.HandleAsync(query, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return Ok(result.Value);
    }

    /// <summary>
    /// Obtient la liste paginée des dossiers médicaux d'un patient, avec un filtre facultatif sur le type de dossier.
    /// </summary>
    [HttpGet("patient/{patientId}")]
    [ProducesResponseType(typeof(PagedResult<MedicalRecordResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetByPatientId(
        [FromServices] IQueryHandler<GetMedicalRecordsByPatientIdQuery, Result<PagedResult<MedicalRecordResponse>>> handler,
        Guid patientId,
        [FromQuery] string? recordType = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new GetMedicalRecordsByPatientIdQuery(patientId, recordType, page, pageSize);
        var result = await handler.HandleAsync(query, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return Ok(result.Value);
    }

    /// <summary>
    /// Crée un dossier médical.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(MedicalRecordResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(
        [FromServices] ICommandHandler<CreateMedicalRecordCommand, Result<MedicalRecordResponse>> handler,
        [FromBody] CreateMedicalRecordRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateMedicalRecordCommand(
            request.PatientId,
            request.RecordType,
            request.Title,
            request.Content,
            request.RecordDate);

        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value.Id },
            result.Value);
    }

    /// <summary>
    /// Met à jour un dossier médical existant.
    /// </summary>
    [HttpPut("{id}")]
    [ProducesResponseType(typeof(MedicalRecordResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(
        [FromServices] ICommandHandler<UpdateMedicalRecordCommand, Result<MedicalRecordResponse>> handler,
        Guid id,
        [FromBody] UpdateMedicalRecordRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UpdateMedicalRecordCommand(id, request.Title, request.Content, request.RecordDate);

        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return Ok(result.Value);
    }

    /// <summary>
    /// Supprime un dossier médical (suppression logique).
    /// </summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(
        [FromServices] ICommandHandler<DeleteMedicalRecordCommand, Result> handler,
        Guid id,
        CancellationToken cancellationToken)
    {
        var command = new DeleteMedicalRecordCommand(id);
        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return NoContent();
    }

}
