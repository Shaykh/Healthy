using Healthy.Appointment.Application.Commands.RescheduleAppointment;
using Healthy.Appointment.Application.Common;
using Healthy.Appointment.Application.Tests.Helpers;
using Healthy.Appointment.Domain.Common;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.Domain.ValueObjects;
using Moq;
using Shouldly;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Application.Tests.Commands.RescheduleAppointment;

public class RescheduleAppointmentCommandHandlerTests
{
    private readonly Mock<IAppointmentRepository> _repositoryMock;
    private readonly Mock<IDomainEventDispatcher> _eventDispatcherMock;
    private readonly RescheduleAppointmentCommandHandler _handler;

    public RescheduleAppointmentCommandHandlerTests()
    {
        _repositoryMock = new Mock<IAppointmentRepository>();
        _eventDispatcherMock = new Mock<IDomainEventDispatcher>();
        _handler = new RescheduleAppointmentCommandHandler(_repositoryMock.Object, _eventDispatcherMock.Object);
    }

    [Fact]
    public async Task GivenValidAppointment_WhenRescheduling_ThenAppointmentIsRescheduled()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var appointment = TestDataBuilder.CreateAppointment(id: appointmentId);
        var newStartTime = DateTime.UtcNow.AddDays(2);
        var newEndTime = newStartTime.AddHours(1);
        var command = new RescheduleAppointmentCommand(appointmentId, newStartTime, newEndTime);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(appointment));

        _repositoryMock
            .Setup(r => r.HasOverlappingAppointmentAsync(It.IsAny<StaffId>(), It.IsAny<AppointmentTime>(), appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(false));

        _repositoryMock
            .Setup(r => r.UpdateAsync(It.IsAny<AppointmentAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        _eventDispatcherMock
            .Setup(e => e.DispatchAsync(It.IsAny<IEnumerable<Domain.Events.IDomainEvent>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.StartTime.ShouldBe(newStartTime);
        result.Value.EndTime.ShouldBe(newEndTime);
        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<AppointmentAggregate>(), It.IsAny<CancellationToken>()), Times.Once);
        _eventDispatcherMock.Verify(e => e.DispatchAsync(It.IsAny<IEnumerable<Domain.Events.IDomainEvent>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenNonExistentAppointment_WhenRescheduling_ThenReturnsNotFound()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var command = new RescheduleAppointmentCommand(appointmentId, DateTime.UtcNow.AddDays(2), DateTime.UtcNow.AddDays(2).AddHours(1));

        _repositoryMock
            .Setup(r => r.GetByIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<AppointmentAggregate>(Error.NotFound("Appointment", appointmentId)));

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("NotFound");
    }

    [Fact]
    public async Task GivenInvalidAppointmentTime_WhenRescheduling_ThenReturnsFailure()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var appointment = TestDataBuilder.CreateAppointment(id: appointmentId);
        var command = new RescheduleAppointmentCommand(appointmentId, DateTime.UtcNow.AddDays(2), DateTime.UtcNow.AddDays(2).AddHours(-1)); // End before start

        _repositoryMock
            .Setup(r => r.GetByIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(appointment));

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Validation");
    }

    [Fact]
    public async Task GivenOverlappingAppointment_WhenRescheduling_ThenReturnsConflictError()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var appointment = TestDataBuilder.CreateAppointment(id: appointmentId);
        var newStartTime = DateTime.UtcNow.AddDays(2);
        var newEndTime = newStartTime.AddHours(1);
        var command = new RescheduleAppointmentCommand(appointmentId, newStartTime, newEndTime);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(appointment));

        _repositoryMock
            .Setup(r => r.HasOverlappingAppointmentAsync(It.IsAny<StaffId>(), It.IsAny<AppointmentTime>(), appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(true));

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Conflict");
    }
}
