using System.Net;
using Healthy.Billing.Api.Controllers;
using Healthy.Billing.Application.Commands.CreateInvoice;
using Healthy.Billing.Application.Commands.DeleteInvoice;
using Healthy.Billing.Application.Commands.UpdateInvoice;
using Healthy.Billing.Application.DTOs;
using Healthy.Billing.Application.Queries.GetInvoiceById;
using Healthy.Billing.Application.Queries.GetInvoices;
using Healthy.Billing.Domain;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Shouldly;
using Xunit;

namespace Healthy.Billing.Api.Tests.Controllers;

public class InvoicesControllerTests
{
    private readonly Mock<IQueryHandler<GetInvoiceByIdQuery, Result<InvoiceResponse>>> _getByIdHandlerMock = new();
    private readonly Mock<IQueryHandler<GetInvoicesQuery, Result<PagedResult<InvoiceResponse>>>> _getListHandlerMock = new();
    private readonly Mock<ICommandHandler<CreateInvoiceCommand, Result<InvoiceResponse>>> _createHandlerMock = new();
    private readonly Mock<ICommandHandler<UpdateInvoiceCommand, Result<InvoiceResponse>>> _updateHandlerMock = new();
    private readonly Mock<ICommandHandler<DeleteInvoiceCommand, Result>> _deleteHandlerMock = new();
    private readonly InvoicesController _controller;

    public InvoicesControllerTests()
    {
        _controller = new InvoicesController();
    }

    [Fact]
    public async Task GivenValidId_WhenGettingById_ThenReturnsOkWithInvoice()
    {
        var id = Guid.NewGuid();
        var response = new InvoiceResponse
        {
            Id = id,
            PatientId = Guid.NewGuid(),
            InvoiceNumber = "INV-2025-00001",
            Status = InvoiceStatus.Issued,
            Amount = 150m,
            Currency = "USD",
            IssueDate = DateOnly.FromDateTime(DateTime.UtcNow)
        };

        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetInvoiceByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(response));

        var result = await _controller.GetById(_getByIdHandlerMock.Object, id, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
        (result as OkObjectResult)!.Value.ShouldBe(response);
    }

    [Fact]
    public async Task GivenNonExistentId_WhenGettingById_ThenReturnsNotFound()
    {
        var id = Guid.NewGuid();
        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetInvoiceByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<InvoiceResponse>(Error.NotFound("Invoice", id)));

        var result = await _controller.GetById(_getByIdHandlerMock.Object, id, CancellationToken.None);

        var notFoundResult = result.ShouldBeOfType<ObjectResult>();
        notFoundResult.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GivenFilters_WhenGettingList_ThenSendsCorrectQuery()
    {
        var patientId = Guid.NewGuid();
        var listResponse = PagedResult<InvoiceResponse>.Create([], 1, 20, 0);

        _getListHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetInvoicesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(listResponse));

        var result = await _controller.GetList(_getListHandlerMock.Object, patientId, InvoiceStatus.Paid, 2, 10, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
        _getListHandlerMock.Verify(m => m.HandleAsync(
            It.Is<GetInvoicesQuery>(q => q.PatientId == patientId && q.Status == InvoiceStatus.Paid && q.Page == 2 && q.PageSize == 10),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenValidRequest_WhenCreating_ThenReturnsCreated()
    {
        var response = new InvoiceResponse
        {
            Id = Guid.NewGuid(),
            PatientId = Guid.NewGuid(),
            InvoiceNumber = "INV-2025-00001",
            Status = InvoiceStatus.Draft,
            Amount = 100m,
            Currency = "USD",
            IssueDate = DateOnly.FromDateTime(DateTime.UtcNow)
        };

        _createHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreateInvoiceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(response));

        var result = await _controller.Create(_createHandlerMock.Object, new CreateInvoiceRequest
        {
            PatientId = response.PatientId,
            Status = InvoiceStatus.Draft,
            Amount = 100m,
            Currency = "USD"
        }, CancellationToken.None);

        result.ShouldBeOfType<CreatedAtActionResult>();
    }

    [Fact]
    public async Task GivenValidationErrorOnCreate_WhenCreating_ThenReturnsBadRequest()
    {
        _createHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreateInvoiceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<InvoiceResponse>(Error.Validation("Patient ID is required.")));

        var result = await _controller.Create(_createHandlerMock.Object, new CreateInvoiceRequest
        {
            PatientId = Guid.Empty,
            Status = InvoiceStatus.Draft,
            Amount = 100m,
            Currency = "USD"
        }, CancellationToken.None);

        var badRequestResult = result.ShouldBeOfType<ObjectResult>();
        badRequestResult.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GivenConflictOnCreate_WhenCreating_ThenReturnsConflict()
    {
        _createHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreateInvoiceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<InvoiceResponse>(Error.Conflict("Invoice number already exists.")));

        var result = await _controller.Create(_createHandlerMock.Object, new CreateInvoiceRequest
        {
            PatientId = Guid.NewGuid(),
            Status = InvoiceStatus.Draft,
            Amount = 100m,
            Currency = "USD"
        }, CancellationToken.None);

        var conflictResult = result.ShouldBeOfType<ObjectResult>();
        conflictResult.StatusCode.ShouldBe((int)HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task GivenValidRequest_WhenUpdating_ThenReturnsOk()
    {
        var id = Guid.NewGuid();
        var response = new InvoiceResponse
        {
            Id = id,
            PatientId = Guid.NewGuid(),
            InvoiceNumber = "INV-2025-00001",
            Status = InvoiceStatus.Paid,
            Amount = 200m,
            Currency = "EUR",
            IssueDate = DateOnly.FromDateTime(DateTime.UtcNow)
        };

        _updateHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<UpdateInvoiceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(response));

        var result = await _controller.Update(_updateHandlerMock.Object, id, new UpdateInvoiceRequest
        {
            Status = InvoiceStatus.Paid,
            Amount = 200m,
            Currency = "EUR"
        }, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task GivenNonExistentId_WhenUpdating_ThenReturnsNotFound()
    {
        var id = Guid.NewGuid();
        _updateHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<UpdateInvoiceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<InvoiceResponse>(Error.NotFound("Invoice", id)));

        var result = await _controller.Update(_updateHandlerMock.Object, id, new UpdateInvoiceRequest
        {
            Status = InvoiceStatus.Issued,
            Amount = 100m,
            Currency = "USD"
        }, CancellationToken.None);

        var notFoundResult = result.ShouldBeOfType<ObjectResult>();
        notFoundResult.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GivenGetListFails_WhenGettingList_ThenReturnsErrorStatusCode()
    {
        _getListHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetInvoicesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<PagedResult<InvoiceResponse>>(new Error("Internal", "Database error")));

        var result = await _controller.GetList(_getListHandlerMock.Object, null, null, 1, 20, CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>();
        (result as ObjectResult)!.StatusCode.ShouldBe(500);
    }

    [Fact]
    public async Task GivenNonExistentId_WhenDeleting_ThenReturnsNotFound()
    {
        var id = Guid.NewGuid();
        _deleteHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<DeleteInvoiceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure(Error.NotFound("Invoice", id)));

        var result = await _controller.Delete(_deleteHandlerMock.Object, id, CancellationToken.None);

        var notFoundResult = result.ShouldBeOfType<ObjectResult>();
        notFoundResult.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GivenValidId_WhenDeleting_ThenReturnsNoContent()
    {
        var id = Guid.NewGuid();
        _deleteHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<DeleteInvoiceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var result = await _controller.Delete(_deleteHandlerMock.Object, id, CancellationToken.None);

        result.ShouldBeOfType<NoContentResult>();
    }

    [Fact]
    public async Task GivenValidationError_WhenAnyOperation_ThenReturnsBadRequest()
    {
        var id = Guid.NewGuid();
        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetInvoiceByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<InvoiceResponse>(Error.Validation("Validation failed")));

        var result = await _controller.GetById(_getByIdHandlerMock.Object, id, CancellationToken.None);

        var objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GivenInvalidOperationError_WhenAnyOperation_ThenReturnsBadRequest()
    {
        var id = Guid.NewGuid();
        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetInvoiceByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<InvoiceResponse>(Error.InvalidOperation("Invalid operation")));

        var result = await _controller.GetById(_getByIdHandlerMock.Object, id, CancellationToken.None);

        var objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GivenUnknownError_WhenAnyOperation_ThenReturnsInternalServerError()
    {
        var id = Guid.NewGuid();
        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetInvoiceByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<InvoiceResponse>(new Error("Unknown", "Unknown error")));

        var result = await _controller.GetById(_getByIdHandlerMock.Object, id, CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>();
        (result as ObjectResult)!.StatusCode.ShouldBe(500);
    }
}
