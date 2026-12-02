using System.Net;
using Healthy.Patient.Api.Controllers;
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
using Microsoft.AspNetCore.Mvc;
using Moq;
using Shouldly;

namespace Healthy.Patient.Api.Tests.Controllers;

/// <summary>
/// Tests unitaires de <c>PatientsController</c> : les handlers sont simulés (Moq).
/// </summary>
public class PatientsControllerTests
{
    private readonly Mock<IQueryHandler<GetPatientByIdQuery, Result<PatientResponse>>> _getByIdHandlerMock = new();
    private readonly Mock<IQueryHandler<GetPatientsQuery, Result<PagedResult<PatientResponse>>>> _getListHandlerMock = new();
    private readonly Mock<ICommandHandler<CreatePatientCommand, Result<PatientResponse>>> _createHandlerMock = new();
    private readonly Mock<ICommandHandler<UpdatePatientCommand, Result<PatientResponse>>> _updateHandlerMock = new();
    private readonly Mock<ICommandHandler<UpdateLastActivityDateCommand, Result<PatientResponse>>> _lastActivityHandlerMock = new();
    private readonly Mock<ICommandHandler<DeletePatientCommand, Result>> _deleteHandlerMock = new();
    private readonly PatientsController _controller;

    public PatientsControllerTests()
    {
        _controller = new PatientsController();
    }

    #region GET /api/patients/{id}

    [Fact]
    public async Task GivenValidPatientId_WhenGettingById_ThenReturnsOkWithPatient()
    {
        var patientId = Guid.NewGuid();
        var patientResponse = new PatientResponse
        {
            Id = patientId,
            PatientNumber = "PAT-2025-00001",
            FirstName = "Jane",
            LastName = "Doe",
            FullName = "Jane Doe",
            DateOfBirth = new DateOnly(1990, 5, 15),
            Email = "jane@example.com",
            PhoneNumber = "+1234567890"
        };

        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetPatientByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(patientResponse));

        var result = await _controller.GetById(_getByIdHandlerMock.Object, patientId, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
        var okResult = result as OkObjectResult;
        okResult!.Value.ShouldBe(patientResponse);
        okResult.StatusCode.ShouldBe((int)HttpStatusCode.OK);
    }

    [Fact]
    public async Task GivenNonExistentPatientId_WhenGettingById_ThenReturnsNotFound()
    {
        var patientId = Guid.NewGuid();
        var error = Error.NotFound("Patient", patientId);

        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetPatientByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<PatientResponse>(error));

        var result = await _controller.GetById(_getByIdHandlerMock.Object, patientId, CancellationToken.None);

        var notFoundResult = result.ShouldBeOfType<ObjectResult>();
        notFoundResult.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
    }

    #endregion

    #region GET /api/patients

    [Fact]
    public async Task GivenValidQuery_WhenGettingList_ThenReturnsOkWithPatientList()
    {
        var patientResponse = new PatientResponse
        {
            Id = Guid.NewGuid(),
            PatientNumber = "PAT-2025-00001",
            FirstName = "Jane",
            LastName = "Doe",
            FullName = "Jane Doe",
            DateOfBirth = new DateOnly(1990, 5, 15)
        };
        var listResponse = PagedResult<PatientResponse>.Create([patientResponse], 1, 20, 1);

        _getListHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetPatientsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(listResponse));

        var result = await _controller.GetList(_getListHandlerMock.Object, null, 1, 20, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
        var okResult = result as OkObjectResult;
        okResult!.Value.ShouldBe(listResponse);
        okResult.StatusCode.ShouldBe((int)HttpStatusCode.OK);
    }

    [Fact]
    public async Task GivenSearchAndPagination_WhenGettingList_ThenSendsCorrectQuery()
    {
        var listResponse = PagedResult<PatientResponse>.Create([], 2, 10, 0);

        _getListHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetPatientsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(listResponse));

        var result = await _controller.GetList(_getListHandlerMock.Object, "John", 2, 10, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
        _getListHandlerMock.Verify(m => m.HandleAsync(
            It.Is<GetPatientsQuery>(q => q.Search == "John" && q.Page == 2 && q.PageSize == 10),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region POST /api/patients

    [Fact]
    public async Task GivenValidCreateRequest_WhenCreating_ThenReturnsCreated()
    {
        var request = new CreatePatientRequest
        {
            FirstName = "Jane",
            LastName = "Doe",
            DateOfBirth = new DateOnly(1990, 5, 15),
            Email = "jane@example.com",
            PhoneNumber = "+1234567890"
        };
        var patientResponse = new PatientResponse
        {
            Id = Guid.NewGuid(),
            PatientNumber = "PAT-2025-00001",
            FirstName = request.FirstName,
            LastName = request.LastName,
            FullName = "Jane Doe",
            DateOfBirth = request.DateOfBirth,
            Email = request.Email,
            PhoneNumber = request.PhoneNumber
        };

        _createHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreatePatientCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(patientResponse));

        var result = await _controller.Create(_createHandlerMock.Object, request, CancellationToken.None);

        result.ShouldBeOfType<CreatedAtActionResult>();
        var createdResult = result as CreatedAtActionResult;
        createdResult!.StatusCode.ShouldBe((int)HttpStatusCode.Created);
        createdResult.Value.ShouldBe(patientResponse);
        createdResult.ActionName.ShouldBe(nameof(_controller.GetById));
    }

    [Fact]
    public async Task GivenInvalidCreateRequest_WhenCreating_ThenReturnsBadRequest()
    {
        var request = new CreatePatientRequest
        {
            FirstName = "Jane",
            LastName = "Doe",
            DateOfBirth = new DateOnly(1990, 5, 15)
        };
        var error = Error.Validation("First name is required.");

        _createHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreatePatientCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<PatientResponse>(error));

        var result = await _controller.Create(_createHandlerMock.Object, request, CancellationToken.None);

        var badRequestResult = result.ShouldBeOfType<ObjectResult>();
        badRequestResult.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GivenConflictOnCreate_WhenCreating_ThenReturnsConflict()
    {
        var request = new CreatePatientRequest
        {
            FirstName = "Jane",
            LastName = "Doe",
            DateOfBirth = new DateOnly(1990, 5, 15)
        };
        var error = Error.Conflict("Patient number PAT-2025-00001 already exists.");

        _createHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreatePatientCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<PatientResponse>(error));

        var result = await _controller.Create(_createHandlerMock.Object, request, CancellationToken.None);

        var conflictResult = result.ShouldBeOfType<ObjectResult>();
        conflictResult.StatusCode.ShouldBe((int)HttpStatusCode.Conflict);
    }

    #endregion

    #region PUT /api/patients/{id}

    [Fact]
    public async Task GivenValidUpdateRequest_WhenUpdating_ThenReturnsOk()
    {
        var patientId = Guid.NewGuid();
        var request = new UpdatePatientRequest
        {
            FirstName = "Jane",
            LastName = "Smith",
            DateOfBirth = new DateOnly(1992, 3, 10),
            Email = "jane.smith@example.com"
        };
        var patientResponse = new PatientResponse
        {
            Id = patientId,
            PatientNumber = "PAT-2025-00001",
            FirstName = request.FirstName,
            LastName = request.LastName,
            FullName = "Jane Smith",
            DateOfBirth = request.DateOfBirth,
            Email = request.Email
        };

        _updateHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<UpdatePatientCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(patientResponse));

        var result = await _controller.Update(_updateHandlerMock.Object, patientId, request, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
        var okResult = result as OkObjectResult;
        okResult!.Value.ShouldBe(patientResponse);
        okResult.StatusCode.ShouldBe((int)HttpStatusCode.OK);
    }

    [Fact]
    public async Task GivenNonExistentPatientId_WhenUpdating_ThenReturnsNotFound()
    {
        var patientId = Guid.NewGuid();
        var request = new UpdatePatientRequest
        {
            FirstName = "Jane",
            LastName = "Doe",
            DateOfBirth = new DateOnly(1990, 5, 15)
        };
        var error = Error.NotFound("Patient", patientId);

        _updateHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<UpdatePatientCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<PatientResponse>(error));

        var result = await _controller.Update(_updateHandlerMock.Object, patientId, request, CancellationToken.None);

        var notFoundResult = result.ShouldBeOfType<ObjectResult>();
        notFoundResult.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GivenValidationErrorOnUpdate_WhenUpdating_ThenReturnsBadRequest()
    {
        var patientId = Guid.NewGuid();
        var request = new UpdatePatientRequest
        {
            FirstName = "",
            LastName = "Doe",
            DateOfBirth = new DateOnly(1990, 5, 15)
        };
        var error = Error.Validation("First name is required.");

        _updateHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<UpdatePatientCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<PatientResponse>(error));

        var result = await _controller.Update(_updateHandlerMock.Object, patientId, request, CancellationToken.None);

        var badRequestResult = result.ShouldBeOfType<ObjectResult>();
        badRequestResult.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
    }

    #endregion

    #region PATCH /api/patients/{id}/last-activity

    [Fact]
    public async Task GivenExistingPatientId_WhenUpdatingLastActivityDate_ThenReturnsOkWithPatient()
    {
        var patientId = Guid.NewGuid();
        var patientResponse = new PatientResponse
        {
            Id = patientId,
            PatientNumber = "PAT-2025-00001",
            FirstName = "Jane",
            LastName = "Doe",
            FullName = "Jane Doe",
            DateOfBirth = new DateOnly(1990, 5, 15),
            LastActivityDate = DateTimeOffset.UtcNow
        };

        _lastActivityHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<UpdateLastActivityDateCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(patientResponse));

        var result = await _controller.UpdateLastActivityDate(_lastActivityHandlerMock.Object, patientId, CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
        var okResult = result as OkObjectResult;
        okResult!.Value.ShouldBe(patientResponse);
        okResult.StatusCode.ShouldBe((int)HttpStatusCode.OK);
    }

    [Fact]
    public async Task GivenNonExistentPatientId_WhenUpdatingLastActivityDate_ThenReturnsNotFound()
    {
        var patientId = Guid.NewGuid();
        var error = Error.NotFound("Patient", patientId);

        _lastActivityHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<UpdateLastActivityDateCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<PatientResponse>(error));

        var result = await _controller.UpdateLastActivityDate(_lastActivityHandlerMock.Object, patientId, CancellationToken.None);

        var notFoundResult = result.ShouldBeOfType<ObjectResult>();
        notFoundResult.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
    }

    #endregion

    #region DELETE /api/patients/{id}

    [Fact]
    public async Task GivenExistingPatientId_WhenDeleting_ThenReturnsNoContent()
    {
        var patientId = Guid.NewGuid();

        _deleteHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<DeletePatientCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var result = await _controller.Delete(_deleteHandlerMock.Object, patientId, CancellationToken.None);

        result.ShouldBeOfType<NoContentResult>();
        var noContentResult = result as NoContentResult;
        noContentResult!.StatusCode.ShouldBe((int)HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task GivenNonExistentPatientId_WhenDeleting_ThenReturnsNotFound()
    {
        var patientId = Guid.NewGuid();
        var error = Error.NotFound("Patient", patientId);

        _deleteHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<DeletePatientCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure(error));

        var result = await _controller.Delete(_deleteHandlerMock.Object, patientId, CancellationToken.None);

        var notFoundResult = result.ShouldBeOfType<ObjectResult>();
        notFoundResult.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
    }

    #endregion

    #region Error Mapping Tests

    [Fact]
    public async Task GivenValidationError_WhenAnyOperation_ThenReturnsBadRequest()
    {
        var patientId = Guid.NewGuid();
        var error = Error.Validation("Validation failed");

        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetPatientByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<PatientResponse>(error));

        var result = await _controller.GetById(_getByIdHandlerMock.Object, patientId, CancellationToken.None);

        var objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GivenInvalidOperationError_WhenAnyOperation_ThenReturnsBadRequest()
    {
        var patientId = Guid.NewGuid();
        var error = Error.InvalidOperation("Invalid operation");

        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetPatientByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<PatientResponse>(error));

        var result = await _controller.GetById(_getByIdHandlerMock.Object, patientId, CancellationToken.None);

        var objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GivenUnknownError_WhenAnyOperation_ThenReturnsInternalServerError()
    {
        var patientId = Guid.NewGuid();
        var error = new Error("Unknown", "Unknown error");

        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetPatientByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<PatientResponse>(error));

        var result = await _controller.GetById(_getByIdHandlerMock.Object, patientId, CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>();
        var objectResult = result as ObjectResult;
        objectResult!.StatusCode.ShouldBe((int)HttpStatusCode.InternalServerError);
    }

    #endregion
}
