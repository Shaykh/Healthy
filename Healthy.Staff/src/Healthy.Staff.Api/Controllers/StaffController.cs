using Asp.Versioning;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Healthy.Staff.Application.Commands.CreateStaff;
using Healthy.Staff.Application.Commands.DeleteStaff;
using Healthy.Staff.Application.Commands.UpdateStaff;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Queries.GetStaff;
using Healthy.Staff.Application.Queries.GetStaffById;
using Healthy.Staff.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Staff.Api.Controllers;

/// <summary>
/// Contrôleur de gestion des membres du personnel.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/[controller]")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize(Policy = Policies.RequireReceptionistOrAbove)]
public sealed class StaffController : ControllerBase
{
    /// <summary>
    /// Obtient un membre du personnel par son identifiant.
    /// </summary>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(StaffResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(
        [FromServices] IQueryHandler<GetStaffByIdQuery, Result<StaffResponse>> handler,
        Guid id,
        CancellationToken cancellationToken)
    {
        var query = new GetStaffByIdQuery(id);
        var result = await handler.HandleAsync(query, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return Ok(result.Value);
    }

    /// <summary>
    /// Obtient une liste paginée de membres du personnel, avec une recherche facultative et des filtres sur le type de personnel (0 = Medical, 1 = NonMedical) et sur le rôle.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<StaffResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetList(
        [FromServices] IQueryHandler<GetStaffQuery, Result<PagedResult<StaffResponse>>> handler,
        [FromQuery] string? search = null,
        [FromQuery] StaffType? staffType = null,
        [FromQuery] string? role = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new GetStaffQuery(search, staffType, role, page, pageSize);
        var result = await handler.HandleAsync(query, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return Ok(result.Value);
    }

    /// <summary>
    /// Crée un membre du personnel.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(StaffResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromServices] ICommandHandler<CreateStaffCommand, Result<StaffResponse>> handler,
        [FromBody] CreateStaffRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateStaffCommand(
            request.FirstName,
            request.LastName,
            request.StaffType,
            request.Role,
            request.Department,
            request.Specialties,
            request.Schedule,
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
    /// Met à jour un membre du personnel existant.
    /// </summary>
    [HttpPut("{id}")]
    [ProducesResponseType(typeof(StaffResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(
        [FromServices] ICommandHandler<UpdateStaffCommand, Result<StaffResponse>> handler,
        Guid id,
        [FromBody] UpdateStaffRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UpdateStaffCommand(
            id,
            request.FirstName,
            request.LastName,
            request.StaffType,
            request.Role,
            request.Department,
            request.Specialties,
            request.Schedule,
            request.Email,
            request.PhoneNumber);

        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return Ok(result.Value);
    }

    /// <summary>
    /// Supprime un membre du personnel (suppression logique).
    /// </summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(
        [FromServices] ICommandHandler<DeleteStaffCommand, Result> handler,
        Guid id,
        CancellationToken cancellationToken)
    {
        var command = new DeleteStaffCommand(id);
        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return NoContent();
    }

}
