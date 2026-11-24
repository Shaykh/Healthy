using Healthy.Staff.Application.Commands.CreateStaff;
using Healthy.Staff.Application.Commands.DeleteStaff;
using Healthy.Staff.Application.Commands.UpdateStaff;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Queries.GetStaff;
using Healthy.Staff.Application.Queries.GetStaffById;
using Healthy.Staff.Api.Controllers;
using Healthy.Staff.Domain;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Shouldly;
using System.Net;

namespace Healthy.Staff.Api.Tests.Controllers;

public class StaffControllerTests
{
    private readonly Mock<IQueryHandler<GetStaffByIdQuery, Result<StaffResponse>>> _getByIdHandlerMock = new();
    private readonly Mock<IQueryHandler<GetStaffQuery, Result<PagedResult<StaffResponse>>>> _getListHandlerMock = new();
    private readonly Mock<ICommandHandler<CreateStaffCommand, Result<StaffResponse>>> _createHandlerMock = new();
    private readonly Mock<ICommandHandler<UpdateStaffCommand, Result<StaffResponse>>> _updateHandlerMock = new();
    private readonly Mock<ICommandHandler<DeleteStaffCommand, Result>> _deleteHandlerMock = new();
    private readonly StaffController _controller;

    public StaffControllerTests()
    {
        _controller = new StaffController();
    }

    [Fact]
    public async Task GivenValidId_WhenGettingById_ThenReturnsOkWithStaff()
    {
        var id = Guid.NewGuid();
        var response = new StaffResponse
        {
            Id = id,
            EmployeeNumber = "EMP-2025-00001",
            FirstName = "John",
            LastName = "Doe",
            FullName = "John Doe",
            StaffType = StaffType.Medical,
            Role = "Doctor",
            Department = "Cardiology"
        };

        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetStaffByIdQuery>(), It.IsAny<CancellationToken>()))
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
            .Setup(m => m.HandleAsync(It.IsAny<GetStaffByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<StaffResponse>(Error.NotFound("Staff", id)));

        var result = await _controller.GetById(_getByIdHandlerMock.Object, id, CancellationToken.None);

        var notFoundResult = result.ShouldBeOfType<ObjectResult>();
        notFoundResult.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GivenSearchAndRole_WhenGettingList_ThenSendsCorrectQuery()
    {
        var listResponse = PagedResult<StaffResponse>.Create([], 1, 20, 0);

        _getListHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetStaffQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(listResponse));

        var result = await _controller.GetList(_getListHandlerMock.Object, "john", StaffType.Medical, "Doctor", 1, 20, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
        _getListHandlerMock.Verify(m => m.HandleAsync(
            It.Is<GetStaffQuery>(q => q.Search == "john" && q.StaffType == StaffType.Medical && q.Role == "Doctor" && q.Page == 1 && q.PageSize == 20),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenValidRequest_WhenCreating_ThenReturnsCreated()
    {
        var response = new StaffResponse
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = "EMP-2025-00001",
            FirstName = "Jane",
            LastName = "Smith",
            FullName = "Jane Smith",
            StaffType = StaffType.Medical,
            Role = "Nurse"
        };

        _createHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreateStaffCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(response));

        var result = await _controller.Create(_createHandlerMock.Object, new CreateStaffRequest
        {
            FirstName = "Jane",
            LastName = "Smith",
            StaffType = StaffType.Medical,
            Role = "Nurse",
            Department = "Emergency",
            Specialties = []
        }, CancellationToken.None);

        result.ShouldBeOfType<CreatedAtActionResult>();
    }

    [Fact]
    public async Task GivenValidationErrorOnCreate_WhenCreating_ThenReturnsBadRequest()
    {
        _createHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreateStaffCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<StaffResponse>(Error.Validation("First name is required.")));

        var result = await _controller.Create(_createHandlerMock.Object, new CreateStaffRequest
        {
            FirstName = "",
            LastName = "Doe",
            StaffType = StaffType.Medical,
            Role = "Doctor",
            Department = "Emergency"
        }, CancellationToken.None);

        var badRequestResult = result.ShouldBeOfType<ObjectResult>();
        badRequestResult.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GivenConflictOnCreate_WhenCreating_ThenReturnsConflict()
    {
        _createHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreateStaffCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<StaffResponse>(Error.Conflict("Employee number already exists.")));

        var result = await _controller.Create(_createHandlerMock.Object, new CreateStaffRequest
        {
            FirstName = "Jane",
            LastName = "Smith",
            StaffType = StaffType.Medical,
            Role = "Nurse",
            Department = "Emergency",
            Specialties = []
        }, CancellationToken.None);

        var conflictResult = result.ShouldBeOfType<ObjectResult>();
        conflictResult.StatusCode.ShouldBe((int)HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task GivenValidRequest_WhenUpdating_ThenReturnsOk()
    {
        var id = Guid.NewGuid();
        var response = new StaffResponse
        {
            Id = id,
            EmployeeNumber = "EMP-2025-00001",
            FirstName = "Jane",
            LastName = "Smith",
            FullName = "Jane Smith",
            StaffType = StaffType.Medical,
            Role = "Nurse"
        };

        _updateHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<UpdateStaffCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(response));

        var result = await _controller.Update(_updateHandlerMock.Object, id, new UpdateStaffRequest
        {
            FirstName = "Jane",
            LastName = "Smith",
            StaffType = StaffType.Medical,
            Role = "Nurse",
            Department = "Emergency",
            Specialties = []
        }, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task GivenNonExistentId_WhenUpdating_ThenReturnsNotFound()
    {
        var id = Guid.NewGuid();
        _updateHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<UpdateStaffCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<StaffResponse>(Error.NotFound("Staff", id)));

        var result = await _controller.Update(_updateHandlerMock.Object, id, new UpdateStaffRequest
        {
            FirstName = "Jane",
            LastName = "Smith",
            StaffType = StaffType.Medical,
            Role = "Nurse",
            Department = "Emergency",
            Specialties = []
        }, CancellationToken.None);

        var notFoundResult = result.ShouldBeOfType<ObjectResult>();
        notFoundResult.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GivenGetListFails_WhenGettingList_ThenReturnsErrorStatusCode()
    {
        _getListHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetStaffQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<PagedResult<StaffResponse>>(new Error("Internal", "Database error")));

        var result = await _controller.GetList(_getListHandlerMock.Object, null, null, null, 1, 20, CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>();
        (result as ObjectResult)!.StatusCode.ShouldBe(500);
    }

    [Fact]
    public async Task GivenNonExistentId_WhenDeleting_ThenReturnsNotFound()
    {
        var id = Guid.NewGuid();
        _deleteHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<DeleteStaffCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure(Error.NotFound("Staff", id)));

        var result = await _controller.Delete(_deleteHandlerMock.Object, id, CancellationToken.None);

        var notFoundResult = result.ShouldBeOfType<ObjectResult>();
        notFoundResult.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GivenValidId_WhenDeleting_ThenReturnsNoContent()
    {
        var id = Guid.NewGuid();
        _deleteHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<DeleteStaffCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var result = await _controller.Delete(_deleteHandlerMock.Object, id, CancellationToken.None);

        result.ShouldBeOfType<NoContentResult>();
    }

    [Fact]
    public async Task GivenValidationError_WhenAnyOperation_ThenReturnsBadRequest()
    {
        var id = Guid.NewGuid();
        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetStaffByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<StaffResponse>(Error.Validation("Validation failed")));

        var result = await _controller.GetById(_getByIdHandlerMock.Object, id, CancellationToken.None);

        var objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GivenInvalidOperationError_WhenAnyOperation_ThenReturnsBadRequest()
    {
        var id = Guid.NewGuid();
        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetStaffByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<StaffResponse>(Error.InvalidOperation("Invalid operation")));

        var result = await _controller.GetById(_getByIdHandlerMock.Object, id, CancellationToken.None);

        var objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GivenUnknownError_WhenAnyOperation_ThenReturnsInternalServerError()
    {
        var id = Guid.NewGuid();
        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetStaffByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<StaffResponse>(new Error("Unknown", "Unknown error")));

        var result = await _controller.GetById(_getByIdHandlerMock.Object, id, CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>();
        (result as ObjectResult)!.StatusCode.ShouldBe(500);
    }
}
