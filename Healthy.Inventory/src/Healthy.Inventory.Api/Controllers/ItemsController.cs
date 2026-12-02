using Asp.Versioning;
using Healthy.Inventory.Application.Commands.AdjustItemQuantity;
using Healthy.Inventory.Application.Commands.CreateItem;
using Healthy.Inventory.Application.Commands.DeleteItem;
using Healthy.Inventory.Application.Commands.UpdateItem;
using Healthy.Inventory.Application.DTOs;
using Healthy.Inventory.Application.Queries.GetItemById;
using Healthy.Inventory.Application.Queries.GetItems;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Inventory.Api.Controllers;

/// <summary>
/// Contrôleur de gestion des articles de stock.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/[controller]")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize(Policy = Policies.RequireReceptionistOrAbove)]
public sealed class ItemsController : ControllerBase
{
    /// <summary>
    /// Obtient un article de stock par son identifiant.
    /// </summary>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(ItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(
        [FromServices] IQueryHandler<GetItemByIdQuery, Result<ItemResponse>> handler,
        Guid id,
        CancellationToken cancellationToken)
    {
        var query = new GetItemByIdQuery(id);
        var result = await handler.HandleAsync(query, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return Ok(result.Value);
    }

    /// <summary>
    /// Obtient la liste paginée des articles de stock, avec une recherche et un filtre de catégorie facultatifs.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<ItemResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetList(
        [FromServices] IQueryHandler<GetItemsQuery, Result<PagedResult<ItemResponse>>> handler,
        [FromQuery] string? search = null,
        [FromQuery] string? category = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new GetItemsQuery(search, category, page, pageSize);
        var result = await handler.HandleAsync(query, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return Ok(result.Value);
    }

    /// <summary>
    /// Crée un article de stock.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(ItemResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromServices] ICommandHandler<CreateItemCommand, Result<ItemResponse>> handler,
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

        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value.Id },
            result.Value);
    }

    /// <summary>
    /// Met à jour un article de stock existant.
    /// </summary>
    [HttpPut("{id}")]
    [ProducesResponseType(typeof(ItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(
        [FromServices] ICommandHandler<UpdateItemCommand, Result<ItemResponse>> handler,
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

        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return Ok(result.Value);
    }

    /// <summary>
    /// Ajuste la quantité d'un article de stock (positive pour un réapprovisionnement, négative pour une consommation).
    /// </summary>
    [HttpPatch("{id}/quantity")]
    [ProducesResponseType(typeof(ItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> AdjustQuantity(
        [FromServices] ICommandHandler<AdjustItemQuantityCommand, Result<ItemResponse>> handler,
        Guid id,
        [FromBody] AdjustItemQuantityRequest request,
        CancellationToken cancellationToken)
    {
        var command = new AdjustItemQuantityCommand(id, request.QuantityDelta);
        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return Ok(result.Value);
    }

    /// <summary>
    /// Supprime un article de stock (suppression logique).
    /// </summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(
        [FromServices] ICommandHandler<DeleteItemCommand, Result> handler,
        Guid id,
        CancellationToken cancellationToken)
    {
        var command = new DeleteItemCommand(id);
        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return NoContent();
    }

}
