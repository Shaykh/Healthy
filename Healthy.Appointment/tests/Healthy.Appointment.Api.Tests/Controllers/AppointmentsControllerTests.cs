using System.Net;
using Healthy.Appointment.Api.Controllers;
using Healthy.Appointment.Application.Commands.CancelAppointment;
using Healthy.Appointment.Application.Commands.CompleteAppointment;
using Healthy.Appointment.Application.Commands.ConfirmAppointment;
using Healthy.Appointment.Application.Commands.CreateAppointment;
using Healthy.Appointment.Application.Commands.MarkAppointmentAsNoShow;
using Healthy.Appointment.Application.Commands.RescheduleAppointment;
using Healthy.Appointment.Application.Commands.UpdateAppointmentNotes;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Queries.GetAppointmentById;
using Healthy.Appointment.Application.Queries.GetAppointmentsByDateRange;
using Healthy.Appointment.Application.Queries.GetAppointmentsByPatientId;
using Healthy.Appointment.Application.Queries.GetAppointmentsByStaffId;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Shouldly;

namespace Healthy.Appointment.Api.Tests.Controllers;

/// <summary>
/// Tests unitaires de <c>AppointmentsController</c> : les handlers sont simulés (Moq).
/// </summary>
public class AppointmentsControllerTests
{
    private readonly Mock<IQueryHandler<GetAppointmentByIdQuery, Result<AppointmentResponse>>> _getByIdHandlerMock = new();
    private readonly Mock<IQueryHandler<GetAppointmentsByPatientIdQuery, Result<IEnumerable<AppointmentResponse>>>> _getByPatientIdHandlerMock = new();
    private readonly Mock<IQueryHandler<GetAppointmentsByStaffIdQuery, Result<IEnumerable<AppointmentResponse>>>> _getByStaffIdHandlerMock = new();
    private readonly Mock<IQueryHandler<GetAppointmentsByDateRangeQuery, Result<IEnumerable<AppointmentResponse>>>> _getByDateRangeHandlerMock = new();
    private readonly Mock<ICommandHandler<CreateAppointmentCommand, Result<AppointmentResponse>>> _createHandlerMock = new();
    private readonly Mock<ICommandHandler<ConfirmAppointmentCommand, Result>> _confirmHandlerMock = new();
    private readonly Mock<ICommandHandler<CancelAppointmentCommand, Result>> _cancelHandlerMock = new();
    private readonly Mock<ICommandHandler<RescheduleAppointmentCommand, Result<AppointmentResponse>>> _rescheduleHandlerMock = new();
    private readonly Mock<ICommandHandler<UpdateAppointmentNotesCommand, Result>> _updateNotesHandlerMock = new();
    private readonly Mock<ICommandHandler<CompleteAppointmentCommand, Result>> _completeHandlerMock = new();
    private readonly Mock<ICommandHandler<MarkAppointmentAsNoShowCommand, Result>> _noShowHandlerMock = new();
    private readonly AppointmentsController _controller;

    public AppointmentsControllerTests()
    {
        _controller = new AppointmentsController();
    }

    #region GET /api/appointments/{id}

    [Fact]
    public async Task GivenValidAppointmentId_WhenGettingById_ThenReturnsOkWithAppointment()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var appointmentResponse = new AppointmentResponse
        {
            Id = appointmentId,
            Code = "24DR001",
            PatientId = Guid.NewGuid(),
            StaffId = Guid.NewGuid(),
            StartTime = DateTime.UtcNow.AddDays(1),
            EndTime = DateTime.UtcNow.AddDays(1).AddHours(1),
            Status = "Scheduled"
        };

        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetAppointmentByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(appointmentResponse));

        // Act
        var result = await _controller.GetById(_getByIdHandlerMock.Object, appointmentId, CancellationToken.None);

        // Assert
        result.ShouldBeOfType<OkObjectResult>();
        var okResult = result as OkObjectResult;
        okResult!.Value.ShouldBe(appointmentResponse);
        okResult.StatusCode.ShouldBe((int)HttpStatusCode.OK);
    }

    [Fact]
    public async Task GivenNonExistentAppointmentId_WhenGettingById_ThenReturnsNotFound()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var error = Error.NotFound("Appointment", appointmentId);

        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetAppointmentByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<AppointmentResponse>(error));

        // Act
        var result = await _controller.GetById(_getByIdHandlerMock.Object, appointmentId, CancellationToken.None);

        // Assert
        var notFoundResult = result.ShouldBeOfType<ObjectResult>();
        notFoundResult.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
    }

    #endregion

    #region GET /api/appointments/patient/{patientId}

    [Fact]
    public async Task GivenValidPatientId_WhenGettingByPatientId_ThenReturnsOkWithAppointments()
    {
        // Arrange
        var patientId = Guid.NewGuid();
        var appointments = new List<AppointmentResponse>
        {
            new AppointmentResponse
            {
                Id = Guid.NewGuid(),
                Code = "24DR001",
                PatientId = patientId,
                StaffId = Guid.NewGuid(),
                StartTime = DateTime.UtcNow.AddDays(1),
                EndTime = DateTime.UtcNow.AddDays(1).AddHours(1),
                Status = "Scheduled"
            }
        };

        _getByPatientIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetAppointmentsByPatientIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<AppointmentResponse>>(appointments));

        // Act
        var result = await _controller.GetByPatientId(_getByPatientIdHandlerMock.Object, patientId, CancellationToken.None);

        // Assert
        result.ShouldBeOfType<OkObjectResult>();
        var okResult = result as OkObjectResult;
        okResult!.Value.ShouldBe(appointments);
        okResult.StatusCode.ShouldBe((int)HttpStatusCode.OK);
    }

    #endregion

    #region GET /api/appointments/staff/{staffId}

    [Fact]
    public async Task GivenValidStaffId_WhenGettingByStaffId_ThenReturnsOkWithAppointments()
    {
        // Arrange
        var staffId = Guid.NewGuid();
        var appointments = new List<AppointmentResponse>
        {
            new AppointmentResponse
            {
                Id = Guid.NewGuid(),
                Code = "24DR001",
                PatientId = Guid.NewGuid(),
                StaffId = staffId,
                StartTime = DateTime.UtcNow.AddDays(1),
                EndTime = DateTime.UtcNow.AddDays(1).AddHours(1),
                Status = "Scheduled"
            }
        };

        _getByStaffIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetAppointmentsByStaffIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<AppointmentResponse>>(appointments));

        // Act
        var result = await _controller.GetByStaffId(_getByStaffIdHandlerMock.Object, staffId, CancellationToken.None);

        // Assert
        result.ShouldBeOfType<OkObjectResult>();
        var okResult = result as OkObjectResult;
        okResult!.Value.ShouldBe(appointments);
        okResult.StatusCode.ShouldBe((int)HttpStatusCode.OK);
    }

    #endregion

    #region GET /api/appointments/date-range

    [Fact]
    public async Task GivenValidDateRange_WhenGettingByDateRange_ThenReturnsOkWithAppointments()
    {
        // Arrange
        var startDate = DateTime.UtcNow.Date;
        var endDate = startDate.AddDays(7);
        var appointments = new List<AppointmentResponse>();

        _getByDateRangeHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetAppointmentsByDateRangeQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<AppointmentResponse>>(appointments));

        // Act
        var result = await _controller.GetByDateRange(_getByDateRangeHandlerMock.Object, startDate, endDate, null, null, CancellationToken.None);

        // Assert
        result.ShouldBeOfType<OkObjectResult>();
        var okResult = result as OkObjectResult;
        okResult!.Value.ShouldBe(appointments);
        okResult.StatusCode.ShouldBe((int)HttpStatusCode.OK);
    }

    #endregion

    #region POST /api/appointments

    [Fact]
    public async Task GivenValidCreateRequest_WhenCreating_ThenReturnsCreated()
    {
        // Arrange
        var request = new CreateAppointmentRequest
        {
            PatientId = Guid.NewGuid(),
            StaffId = Guid.NewGuid(),
            StaffCode = "DR",
            StartTime = DateTime.UtcNow.AddDays(1),
            EndTime = DateTime.UtcNow.AddDays(1).AddHours(1),
            Notes = "Test appointment"
        };

        var appointmentResponse = new AppointmentResponse
        {
            Id = Guid.NewGuid(),
            Code = "24DR001",
            PatientId = request.PatientId,
            StaffId = request.StaffId,
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            Status = "Scheduled",
            Notes = request.Notes
        };

        _createHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreateAppointmentCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(appointmentResponse));

        // Act
        var result = await _controller.Create(_createHandlerMock.Object, request, CancellationToken.None);

        // Assert
        result.ShouldBeOfType<CreatedAtActionResult>();
        var createdResult = result as CreatedAtActionResult;
        createdResult!.StatusCode.ShouldBe((int)HttpStatusCode.Created);
        createdResult.Value.ShouldBe(appointmentResponse);
        createdResult.ActionName.ShouldBe(nameof(_controller.GetById));
    }

    [Fact]
    public async Task GivenInvalidCreateRequest_WhenCreating_ThenReturnsBadRequest()
    {
        // Arrange
        var request = new CreateAppointmentRequest
        {
            PatientId = Guid.NewGuid(),
            StaffId = Guid.NewGuid(),
            StaffCode = "DR",
            StartTime = DateTime.UtcNow.AddDays(1),
            EndTime = DateTime.UtcNow.AddDays(1).AddHours(1)
        };

        var error = Error.Validation("Invalid appointment time");

        _createHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreateAppointmentCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<AppointmentResponse>(error));

        // Act
        var result = await _controller.Create(_createHandlerMock.Object, request, CancellationToken.None);

        // Assert
        var badRequestResult = result.ShouldBeOfType<ObjectResult>();
        badRequestResult.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GivenConflictOnCreate_WhenCreating_ThenReturnsConflict()
    {
        // Arrange
        var request = new CreateAppointmentRequest
        {
            PatientId = Guid.NewGuid(),
            StaffId = Guid.NewGuid(),
            StaffCode = "DR",
            StartTime = DateTime.UtcNow.AddDays(1),
            EndTime = DateTime.UtcNow.AddDays(1).AddHours(1)
        };

        var error = Error.Conflict("Appointment time conflicts with existing appointment");

        _createHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CreateAppointmentCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<AppointmentResponse>(error));

        // Act
        var result = await _controller.Create(_createHandlerMock.Object, request, CancellationToken.None);

        // Assert
        var conflictResult = result.ShouldBeOfType<ObjectResult>();
        conflictResult.StatusCode.ShouldBe((int)HttpStatusCode.Conflict);
    }

    #endregion

    #region POST /api/appointments/{id}/confirm

    [Fact]
    public async Task GivenValidAppointmentId_WhenConfirming_ThenReturnsNoContent()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();

        _confirmHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<ConfirmAppointmentCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        // Act
        var result = await _controller.Confirm(_confirmHandlerMock.Object, appointmentId, CancellationToken.None);

        // Assert
        result.ShouldBeOfType<NoContentResult>();
        var noContentResult = result as NoContentResult;
        noContentResult!.StatusCode.ShouldBe((int)HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task GivenNonExistentAppointmentId_WhenConfirming_ThenReturnsNotFound()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var error = Error.NotFound("Appointment", appointmentId);

        _confirmHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<ConfirmAppointmentCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure(error));

        // Act
        var result = await _controller.Confirm(_confirmHandlerMock.Object, appointmentId, CancellationToken.None);

        // Assert
        var notFoundResult = result.ShouldBeOfType<ObjectResult>();
        notFoundResult.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
    }

    #endregion

    #region POST /api/appointments/{id}/cancel

    [Fact]
    public async Task GivenValidCancelRequest_WhenCanceling_ThenReturnsNoContent()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var request = new CancelAppointmentRequest { Reason = "Patient request" };

        _cancelHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CancelAppointmentCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        // Act
        var result = await _controller.Cancel(_cancelHandlerMock.Object, appointmentId, request, CancellationToken.None);

        // Assert
        result.ShouldBeOfType<NoContentResult>();
    }

    #endregion

    #region PUT /api/appointments/{id}/reschedule

    [Fact]
    public async Task GivenValidRescheduleRequest_WhenRescheduling_ThenReturnsOk()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var request = new RescheduleAppointmentRequest
        {
            NewStartTime = DateTime.UtcNow.AddDays(2),
            NewEndTime = DateTime.UtcNow.AddDays(2).AddHours(1)
        };

        var appointmentResponse = new AppointmentResponse
        {
            Id = appointmentId,
            Code = "24DR001",
            PatientId = Guid.NewGuid(),
            StaffId = Guid.NewGuid(),
            StartTime = request.NewStartTime,
            EndTime = request.NewEndTime,
            Status = "Scheduled"
        };

        _rescheduleHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<RescheduleAppointmentCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(appointmentResponse));

        // Act
        var result = await _controller.Reschedule(_rescheduleHandlerMock.Object, appointmentId, request, CancellationToken.None);

        // Assert
        result.ShouldBeOfType<OkObjectResult>();
        var okResult = result as OkObjectResult;
        okResult!.Value.ShouldBe(appointmentResponse);
    }

    [Fact]
    public async Task GivenConflictOnReschedule_WhenRescheduling_ThenReturnsConflict()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var request = new RescheduleAppointmentRequest
        {
            NewStartTime = DateTime.UtcNow.AddDays(2),
            NewEndTime = DateTime.UtcNow.AddDays(2).AddHours(1)
        };

        var error = Error.Conflict("Appointment time conflicts with existing appointment");

        _rescheduleHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<RescheduleAppointmentCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<AppointmentResponse>(error));

        // Act
        var result = await _controller.Reschedule(_rescheduleHandlerMock.Object, appointmentId, request, CancellationToken.None);

        // Assert
        var conflictResult = result.ShouldBeOfType<ObjectResult>();
        conflictResult.StatusCode.ShouldBe((int)HttpStatusCode.Conflict);
    }

    #endregion

    #region PUT /api/appointments/{id}/notes

    [Fact]
    public async Task GivenValidUpdateNotesRequest_WhenUpdatingNotes_ThenReturnsNoContent()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var request = new UpdateAppointmentNotesRequest { Notes = "Updated notes" };

        _updateNotesHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<UpdateAppointmentNotesCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        // Act
        var result = await _controller.UpdateNotes(_updateNotesHandlerMock.Object, appointmentId, request, CancellationToken.None);

        // Assert
        result.ShouldBeOfType<NoContentResult>();
    }

    #endregion

    #region POST /api/appointments/{id}/complete

    [Fact]
    public async Task GivenValidAppointmentId_WhenCompleting_ThenReturnsNoContent()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();

        _completeHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<CompleteAppointmentCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        // Act
        var result = await _controller.Complete(_completeHandlerMock.Object, appointmentId, CancellationToken.None);

        // Assert
        result.ShouldBeOfType<NoContentResult>();
    }

    #endregion

    #region POST /api/appointments/{id}/no-show

    [Fact]
    public async Task GivenValidAppointmentId_WhenMarkingAsNoShow_ThenReturnsNoContent()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();

        _noShowHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<MarkAppointmentAsNoShowCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        // Act
        var result = await _controller.MarkAsNoShow(_noShowHandlerMock.Object, appointmentId, CancellationToken.None);

        // Assert
        result.ShouldBeOfType<NoContentResult>();
    }

    #endregion

    #region Error Mapping Tests

    [Fact]
    public async Task GivenValidationError_WhenAnyOperation_ThenReturnsBadRequest()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var error = Error.Validation("Validation failed");

        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetAppointmentByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<AppointmentResponse>(error));

        // Act
        var result = await _controller.GetById(_getByIdHandlerMock.Object, appointmentId, CancellationToken.None);

        // Assert
        var objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GivenInvalidOperationError_WhenAnyOperation_ThenReturnsBadRequest()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var error = Error.InvalidOperation("Invalid operation");

        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetAppointmentByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<AppointmentResponse>(error));

        // Act
        var result = await _controller.GetById(_getByIdHandlerMock.Object, appointmentId, CancellationToken.None);

        // Assert
        var objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GivenUnknownError_WhenAnyOperation_ThenReturnsInternalServerError()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var error = new Error("Unknown", "Unknown error");

        _getByIdHandlerMock
            .Setup(m => m.HandleAsync(It.IsAny<GetAppointmentByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<AppointmentResponse>(error));

        // Act
        var result = await _controller.GetById(_getByIdHandlerMock.Object, appointmentId, CancellationToken.None);

        // Assert
        result.ShouldBeOfType<ObjectResult>();
        var objectResult = result as ObjectResult;
        objectResult!.StatusCode.ShouldBe((int)HttpStatusCode.InternalServerError);
    }

    #endregion
}
