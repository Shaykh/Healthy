using Asp.Versioning;
using Healthy.Inventory.Application.Commands.AdjustItemQuantity;
using Healthy.Inventory.Application.Commands.CreateItem;
using Healthy.Inventory.Application.Commands.DeleteItem;
using Healthy.Inventory.Application.Commands.UpdateItem;
using Healthy.Inventory.Application.DTOs;
using Healthy.Inventory.Application.Queries.GetItemById;
using Healthy.Inventory.Application.Queries.GetItems;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Inventory.Api.Controllers;

/// <summary>
/// Controller for managing inventory items.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/[controller]")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize(Policy = Policies.RequireReceptionistOrAbove)]
public sealed class ItemsController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// Gets an inventory item by ID.
    /// </summary>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(ItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var query = new GetItemByIdQuery(id);
        var result = await mediator.Send(query, cancellationToken);

        if (result.IsFailure)
            return MapErrorToStatusCode(result.Error);

        return Ok(result.Value);
    }

    /// <summary>
    /// Gets a paginated list of inventory items with optional search and category filter.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<ItemResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetList(
        [FromQuery] string? search = null,
        [FromQuery] string? category = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new GetItemsQuery(search, category, page, pageSize);
        var result = await mediator.Send(query, cancellationToken);

        if (result.IsFailure)
            return MapErrorToStatusCode(result.Error);

        return Ok(result.Value);
    }

    /// <summary>
    /// Creates a new inventory item.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(ItemResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromBody] CreateItemRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateItemCommand(
            request.ItemCode,
            request.Name,
            request.Description,
            request.Category,
            request.Quantity,
            request.Unit,
            request.MinimumQuantity);

        var result = await mediator.Send(command, cancellationToken);

        if (result.IsFailure)
            return MapErrorToStatusCode(result.Error);

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value.Id },
            result.Value);
    }

    /// <summary>
    /// Updates an existing inventory item.
    /// </summary>
    [HttpPut("{id}")]
    [ProducesResponseType(typeof(ItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateItemRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UpdateItemCommand(
            id,
            request.Name,
            request.Description,
            request.Category,
            request.Quantity,
            request.Unit,
            request.MinimumQuantity);

        var result = await mediator.Send(command, cancellationToken);

        if (result.IsFailure)
            return MapErrorToStatusCode(result.Error);

        return Ok(result.Value);
    }

    /// <summary>
    /// Adjusts an inventory item's quantity (positive for restock, negative for consumption).
    /// </summary>
    [HttpPatch("{id}/quantity")]
    [ProducesResponseType(typeof(ItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> AdjustQuantity(
        Guid id,
        [FromBody] AdjustItemQuantityRequest request,
        CancellationToken cancellationToken)
    {
        var command = new AdjustItemQuantityCommand(id, request.QuantityDelta);
        var result = await mediator.Send(command, cancellationToken);

        if (result.IsFailure)
            return MapErrorToStatusCode(result.Error);

        return Ok(result.Value);
    }

    /// <summary>
    /// Deletes an inventory item (soft delete).
    /// </summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var command = new DeleteItemCommand(id);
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
