using System.Net;
using Healthy.Inventory.Api.Controllers;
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
using Microsoft.AspNetCore.Mvc;
using Moq;
using Shouldly;

namespace Healthy.Inventory.Api.Tests.Controllers;

public class ItemsControllerTests
{
    private readonly Mock<IQueryHandler<GetItemByIdQuery, Result<ItemResponse>>> _getByIdHandlerMock = new();
    private readonly Mock<IQueryHandler<GetItemsQuery, Result<PagedResult<ItemResponse>>>> _getListHandlerMock = new();
    private readonly Mock<ICommandHandler<CreateItemCommand, Result<ItemResponse>>> _createHandlerMock = new();
    private readonly Mock<ICommandHandler<UpdateItemCommand, Result<ItemResponse>>> _updateHandlerMock = new();
    private readonly Mock<ICommandHandler<AdjustItemQuantityCommand, Result<ItemResponse>>> _adjustHandlerMock = new();
    private readonly Mock<ICommandHandler<DeleteItemCommand, Result>> _deleteHandlerMock = new();
    private readonly ItemsController _controller;

    public ItemsControllerTests()
    {
        _controller = new ItemsController();
    }

    #region GET /api/items/{id}

    [Fact]
    public async Task GivenValidId_WhenGettingById_ThenReturnsOkWithItem()
    {
        var id = Guid.NewGuid();
        var response = new ItemResponse
        {
            Id = id,
            ItemCode = "MED-001",
            Name = "Bandages",
            Category = "Supplies",
            Quantity = 100,
            Unit = "pieces",
            MinimumQuantity = 10
        };

        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetItemByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(response));

        var result = await _controller.GetById(_getByIdHandlerMock.Object, id, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
        (result as OkObjectResult)!.Value.ShouldBe(response);
        (result as OkObjectResult)!.StatusCode.ShouldBe((int)HttpStatusCode.OK);
    }

    [Fact]
    public async Task GivenNonExistentId_WhenGettingById_ThenReturnsNotFound()
    {
        var id = Guid.NewGuid();
        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetItemByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<ItemResponse>(Error.NotFound("InventoryItem", id)));

        var result = await _controller.GetById(_getByIdHandlerMock.Object, id, CancellationToken.None);

        var notFoundResult = result.ShouldBeOfType<ObjectResult>();
        notFoundResult.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
    }

    #endregion

    #region GET /api/items

    [Fact]
    public async Task GivenValidQuery_WhenGettingList_ThenReturnsOkWithItemList()
    {
        var itemResponse = new ItemResponse
        {
            Id = Guid.NewGuid(),
            ItemCode = "MED-001",
            Name = "Bandages",
            Category = "Supplies",
            Quantity = 100,
            Unit = "pieces",
            MinimumQuantity = 10
        };
        var listResponse = PagedResult<ItemResponse>.Create([itemResponse], 1, 20, 1);

        _getListHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetItemsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(listResponse));

        var result = await _controller.GetList(_getListHandlerMock.Object, null, null, 1, 20, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
        var value = (result as OkObjectResult)!.Value as PagedResult<ItemResponse>;
        value.ShouldNotBeNull();
        value!.Items.Count.ShouldBe(1);
        value.Items[0].ShouldBe(itemResponse);
        value.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task GivenSearchAndCategory_WhenGettingList_ThenSendsCorrectQuery()
    {
        var listResponse = PagedResult<ItemResponse>.Create([], 2, 10, 0);

        _getListHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetItemsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(listResponse));

        var result = await _controller.GetList(_getListHandlerMock.Object, "bandages", "Supplies", 2, 10, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
        _getListHandlerMock.Verify(m => m.HandleAsync(
            It.Is<GetItemsQuery>(q => q.Search == "bandages" && q.Category == "Supplies" && q.Page == 2 && q.PageSize == 10),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region POST /api/items

    [Fact]
    public async Task GivenValidCommand_WhenCreating_ThenReturnsCreated()
    {
        var response = new ItemResponse
        {
            Id = Guid.NewGuid(),
            ItemCode = "MED-002",
            Name = "Gloves",
            Category = "Supplies",
            Quantity = 50,
            Unit = "boxes",
            MinimumQuantity = 5
        };

        _createHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreateItemCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(response));

        var result = await _controller.Create(_createHandlerMock.Object, new CreateItemRequest
        {
            ItemCode = "MED-002",
            Name = "Gloves",
            Category = "Supplies",
            Quantity = 50,
            Unit = "boxes",
            MinimumQuantity = 5
        }, CancellationToken.None);

        result.ShouldBeOfType<CreatedAtActionResult>();
        (result as CreatedAtActionResult)!.StatusCode.ShouldBe((int)HttpStatusCode.Created);
        (result as CreatedAtActionResult)!.ActionName.ShouldBe(nameof(_controller.GetById));
    }

    [Fact]
    public async Task GivenValidationErrorOnCreate_WhenCreating_ThenReturnsBadRequest()
    {
        _createHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreateItemCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<ItemResponse>(Error.Validation("Item code is required.")));

        var result = await _controller.Create(_createHandlerMock.Object, new CreateItemRequest
        {
            ItemCode = "",
            Name = "Gloves",
            Category = "Supplies",
            Quantity = 50,
            Unit = "boxes",
            MinimumQuantity = 5
        }, CancellationToken.None);

        var badRequestResult = result.ShouldBeOfType<ObjectResult>();
        badRequestResult.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GivenConflictOnCreate_WhenCreating_ThenReturnsConflict()
    {
        _createHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreateItemCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<ItemResponse>(Error.Conflict("Item code MED-001 already exists.")));

        var result = await _controller.Create(_createHandlerMock.Object, new CreateItemRequest
        {
            ItemCode = "MED-001",
            Name = "Bandages",
            Category = "Supplies",
            Quantity = 100,
            Unit = "pieces",
            MinimumQuantity = 10
        }, CancellationToken.None);

        var conflictResult = result.ShouldBeOfType<ObjectResult>();
        conflictResult.StatusCode.ShouldBe((int)HttpStatusCode.Conflict);
    }

    #endregion

    #region PUT /api/items/{id}

    [Fact]
    public async Task GivenValidUpdateRequest_WhenUpdating_ThenReturnsOk()
    {
        var id = Guid.NewGuid();
        var response = new ItemResponse
        {
            Id = id,
            ItemCode = "MED-001",
            Name = "Bandages Updated",
            Category = "Supplies",
            Quantity = 150,
            Unit = "pieces",
            MinimumQuantity = 20
        };

        _updateHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<UpdateItemCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(response));

        var result = await _controller.Update(_updateHandlerMock.Object, id, new UpdateItemRequest
        {
            Name = "Bandages Updated",
            Category = "Supplies",
            Quantity = 150,
            Unit = "pieces",
            MinimumQuantity = 20
        }, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
        (result as OkObjectResult)!.Value.ShouldBe(response);
    }

    [Fact]
    public async Task GivenNonExistentId_WhenUpdating_ThenReturnsNotFound()
    {
        var id = Guid.NewGuid();
        _updateHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<UpdateItemCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<ItemResponse>(Error.NotFound("InventoryItem", id)));

        var result = await _controller.Update(_updateHandlerMock.Object, id, new UpdateItemRequest
        {
            Name = "Bandages",
            Category = "Supplies",
            Quantity = 100,
            Unit = "pieces",
            MinimumQuantity = 10
        }, CancellationToken.None);

        var notFoundResult = result.ShouldBeOfType<ObjectResult>();
        notFoundResult.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
    }

    #endregion

    #region PATCH /api/items/{id}/quantity

    [Fact]
    public async Task GivenExistingItem_WhenAdjustingQuantity_ThenReturnsOkWithUpdatedItem()
    {
        var id = Guid.NewGuid();
        var response = new ItemResponse
        {
            Id = id,
            ItemCode = "MED-001",
            Name = "Bandages",
            Category = "Supplies",
            Quantity = 150,
            Unit = "pieces",
            MinimumQuantity = 10
        };

        _adjustHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<AdjustItemQuantityCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(response));

        var result = await _controller.AdjustQuantity(_adjustHandlerMock.Object, id, new AdjustItemQuantityRequest { QuantityDelta = 50 }, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
        (result as OkObjectResult)!.Value.ShouldBe(response);
    }

    [Fact]
    public async Task GivenNonExistentId_WhenAdjustingQuantity_ThenReturnsNotFound()
    {
        var id = Guid.NewGuid();
        _adjustHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<AdjustItemQuantityCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<ItemResponse>(Error.NotFound("InventoryItem", id)));

        var result = await _controller.AdjustQuantity(_adjustHandlerMock.Object, id, new AdjustItemQuantityRequest { QuantityDelta = 10 }, CancellationToken.None);

        var notFoundResult = result.ShouldBeOfType<ObjectResult>();
        notFoundResult.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
    }

    #endregion

    #region DELETE /api/items/{id}

    [Fact]
    public async Task GivenExistingId_WhenDeleting_ThenReturnsNoContent()
    {
        var id = Guid.NewGuid();
        _deleteHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<DeleteItemCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var result = await _controller.Delete(_deleteHandlerMock.Object, id, CancellationToken.None);

        result.ShouldBeOfType<NoContentResult>();
    }

    [Fact]
    public async Task GivenNonExistentId_WhenDeleting_ThenReturnsNotFound()
    {
        var id = Guid.NewGuid();
        _deleteHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<DeleteItemCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure(Error.NotFound("InventoryItem", id)));

        var result = await _controller.Delete(_deleteHandlerMock.Object, id, CancellationToken.None);

        var notFoundResult = result.ShouldBeOfType<ObjectResult>();
        notFoundResult.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
    }

    #endregion

    #region Error mapping

    [Fact]
    public async Task GivenValidationError_WhenAnyOperation_ThenReturnsBadRequest()
    {
        var id = Guid.NewGuid();
        var error = Error.Validation("Validation failed");

        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetItemByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<ItemResponse>(error));

        var result = await _controller.GetById(_getByIdHandlerMock.Object, id, CancellationToken.None);

        var objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GivenInvalidOperationError_WhenAnyOperation_ThenReturnsBadRequest()
    {
        var id = Guid.NewGuid();
        var error = Error.InvalidOperation("Invalid operation");

        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetItemByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<ItemResponse>(error));

        var result = await _controller.GetById(_getByIdHandlerMock.Object, id, CancellationToken.None);

        var objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GivenUnknownError_WhenAnyOperation_ThenReturnsInternalServerError()
    {
        var id = Guid.NewGuid();
        var error = new Error("Unknown", "Unknown error");

        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetItemByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<ItemResponse>(error));

        var result = await _controller.GetById(_getByIdHandlerMock.Object, id, CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>();
        (result as ObjectResult)!.StatusCode.ShouldBe((int)HttpStatusCode.InternalServerError);
    }

    #endregion
}
