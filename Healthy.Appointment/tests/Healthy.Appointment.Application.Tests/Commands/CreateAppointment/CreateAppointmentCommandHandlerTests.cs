using Healthy.Appointment.Application.Commands.CreateAppointment;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;
using Moq;
using Shouldly;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Application.Tests.Commands.CreateAppointment;

public class CreateAppointmentCommandHandlerTests
{
    private readonly Mock<IAppointmentRepository> _repositoryMock;
    private readonly Mock<IDomainEventDispatcher> _eventDispatcherMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly CreateAppointmentCommandHandler _handler;

    public CreateAppointmentCommandHandlerTests()
    {
        _repositoryMock = new Mock<IAppointmentRepository>();
        _eventDispatcherMock = new Mock<IDomainEventDispatcher>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _handler = new CreateAppointmentCommandHandler(_repositoryMock.Object, _eventDispatcherMock.Object, _unitOfWorkMock.Object);
    }

    [Fact]
    public async Task GivenValidCommand_WhenHandling_ThenAppointmentIsCreatedAndReturned()
    {
        // Arrange
        var patientId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var staffCode = "DOC";
        var startTime = DateTime.UtcNow.AddDays(1);
        var endTime = startTime.AddHours(1);
        var notes = "Test notes";
        var command = new CreateAppointmentCommand(patientId, staffId, staffCode, startTime, endTime, notes);

        _repositoryMock
            .Setup(r => r.HasOverlappingAppointmentAsync(It.IsAny<StaffId>(), It.IsAny<AppointmentTime>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(false));

        _repositoryMock
            .Setup(r => r.AddWithCodeGenerationAsync(
                It.IsAny<AppointmentAggregate>(),
                It.IsAny<string>(),
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((AppointmentAggregate app, string code, DateTime date, CancellationToken ct) =>
            {
                // Simulate code generation by setting code using reflection (since SetCode is internal)
                var codeProperty = typeof(AppointmentAggregate).GetProperty(nameof(AppointmentAggregate.Code));
                if (codeProperty != null)
                {
                    var generatedCode = AppointmentAggregate.GenerateCode(code, 1, date);
                    codeProperty.SetValue(app, generatedCode);
                }
                return Result.Success(app);
            });

        _eventDispatcherMock
            .Setup(e => e.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        var result = await _handler.HandleAsync(command, CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.PatientId.ShouldBe(patientId);
        result.Value.StaffId.ShouldBe(staffId);
        result.Value.StartTime.ShouldBe(startTime);
        result.Value.EndTime.ShouldBe(endTime);
        result.Value.Notes.ShouldBe(notes);
        result.Value.Status.ShouldBe("Scheduled");
        result.Value.Code.ShouldNotBeNullOrEmpty();

        _repositoryMock.Verify(r => r.AddWithCodeGenerationAsync(
            It.IsAny<AppointmentAggregate>(),
            It.Is<string>(c => c == staffCode),
            It.Is<DateTime>(d => d == startTime),
            It.IsAny<CancellationToken>()), Times.Once);
        _eventDispatcherMock.Verify(e => e.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenInvalidPatientId_WhenHandling_ThenReturnsFailure()
    {
        // Arrange
        var command = new CreateAppointmentCommand(Guid.Empty, Guid.NewGuid(), "DOC", DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(1).AddHours(1));

        // Act
        var result = await _handler.HandleAsync(command, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public async Task GivenInvalidStaffId_WhenHandling_ThenReturnsFailure()
    {
        // Arrange
        var command = new CreateAppointmentCommand(Guid.NewGuid(), Guid.Empty, "DOC", DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(1).AddHours(1));

        // Act
        var result = await _handler.HandleAsync(command, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public async Task GivenInvalidAppointmentTime_WhenHandling_ThenReturnsFailure()
    {
        // Arrange
        var command = new CreateAppointmentCommand(Guid.NewGuid(), Guid.NewGuid(), "DOC", DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(1).AddHours(-1));

        // Act
        var result = await _handler.HandleAsync(command, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public async Task GivenOverlappingAppointment_WhenHandling_ThenReturnsConflictError()
    {
        // Arrange
        var patientId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var startTime = DateTime.UtcNow.AddDays(1);
        var endTime = startTime.AddHours(1);
        var command = new CreateAppointmentCommand(patientId, staffId, "DOC", startTime, endTime);

        _repositoryMock
            .Setup(r => r.HasOverlappingAppointmentAsync(It.IsAny<StaffId>(), It.IsAny<AppointmentTime>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(true));

        // Act
        var result = await _handler.HandleAsync(command, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Conflict);
    }

    [Fact]
    public async Task GivenRepositoryAddFails_WhenHandling_ThenReturnsFailure()
    {
        // Arrange
        var patientId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var startTime = DateTime.UtcNow.AddDays(1);
        var endTime = startTime.AddHours(1);
        var command = new CreateAppointmentCommand(patientId, staffId, "DOC", startTime, endTime);

        _repositoryMock
            .Setup(r => r.HasOverlappingAppointmentAsync(It.IsAny<StaffId>(), It.IsAny<AppointmentTime>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(false));

        _repositoryMock
            .Setup(r => r.AddWithCodeGenerationAsync(
                It.IsAny<AppointmentAggregate>(),
                It.IsAny<string>(),
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<AppointmentAggregate>(Error.InvalidOperation("Database error")));

        // Act
        var result = await _handler.HandleAsync(command, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.InvalidOperation);
    }
}
