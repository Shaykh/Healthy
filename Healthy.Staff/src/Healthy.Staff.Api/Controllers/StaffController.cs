using Asp.Versioning;
using Healthy.Staff.Application.Commands.CreateStaff;
using Healthy.Staff.Application.Commands.DeleteStaff;
using Healthy.Staff.Application.Commands.UpdateStaff;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Queries.GetStaff;
using Healthy.Staff.Application.Queries.GetStaffById;
using Healthy.Staff.Domain;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Staff.Api.Controllers;

/// <summary>
/// Controller for managing staff members.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/[controller]")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize(Policy = Policies.RequireReceptionistOrAbove)]
public sealed class StaffController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// Gets a staff member by ID.
    /// </summary>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(StaffResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var query = new GetStaffByIdQuery(id);
        var result = await mediator.Send(query, cancellationToken);

        if (result.IsFailure)
            return MapErrorToStatusCode(result.Error);

        return Ok(result.Value);
    }

    /// <summary>
    /// Gets a paginated list of staff with optional search, staff type (0=Medical, 1=NonMedical) and role filter.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<StaffResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetList(
        [FromQuery] string? search = null,
        [FromQuery] StaffType? staffType = null,
        [FromQuery] string? role = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new GetStaffQuery(search, staffType, role, page, pageSize);
        var result = await mediator.Send(query, cancellationToken);

        if (result.IsFailure)
            return MapErrorToStatusCode(result.Error);

        return Ok(result.Value);
    }

    /// <summary>
    /// Creates a new staff member.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(StaffResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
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

        var result = await mediator.Send(command, cancellationToken);

        if (result.IsFailure)
            return MapErrorToStatusCode(result.Error);

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value.Id },
            result.Value);
    }

    /// <summary>
    /// Updates an existing staff member.
    /// </summary>
    [HttpPut("{id}")]
    [ProducesResponseType(typeof(StaffResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(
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

        var result = await mediator.Send(command, cancellationToken);

        if (result.IsFailure)
            return MapErrorToStatusCode(result.Error);

        return Ok(result.Value);
    }

    /// <summary>
    /// Deletes a staff member (soft delete).
    /// </summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var command = new DeleteStaffCommand(id);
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
