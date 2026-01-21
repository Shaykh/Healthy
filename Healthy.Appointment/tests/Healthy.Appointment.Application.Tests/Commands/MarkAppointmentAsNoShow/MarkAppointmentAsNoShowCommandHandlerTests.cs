using Healthy.Appointment.Application.Commands.MarkAppointmentAsNoShow;
using Healthy.Appointment.Application.Common;
using Healthy.Appointment.Application.Tests.Helpers;
using Healthy.Appointment.Domain.Common;
using Healthy.Appointment.Domain.Repositories;
using Moq;
using Shouldly;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Application.Tests.Commands.MarkAppointmentAsNoShow;

public class MarkAppointmentAsNoShowCommandHandlerTests
{
    private readonly Mock<IAppointmentRepository> _repositoryMock;
    private readonly Mock<IDomainEventDispatcher> _eventDispatcherMock;
    private readonly MarkAppointmentAsNoShowCommandHandler _handler;

    public MarkAppointmentAsNoShowCommandHandlerTests()
    {
        _repositoryMock = new Mock<IAppointmentRepository>();
        _eventDispatcherMock = new Mock<IDomainEventDispatcher>();
        _handler = new MarkAppointmentAsNoShowCommandHandler(_repositoryMock.Object, _eventDispatcherMock.Object);
    }

    [Fact]
    public async Task GivenValidAppointment_WhenMarkingAsNoShow_ThenAppointmentIsMarkedAsNoShow()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var appointment = TestDataBuilder.CreateAppointment(id: appointmentId);
        appointment.Confirm(); // Must be confirmed before marking as no-show
        var command = new MarkAppointmentAsNoShowCommand(appointmentId);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(appointment));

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
        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<AppointmentAggregate>(), It.IsAny<CancellationToken>()), Times.Once);
        _eventDispatcherMock.Verify(e => e.DispatchAsync(It.IsAny<IEnumerable<Domain.Events.IDomainEvent>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenNonExistentAppointment_WhenMarkingAsNoShow_ThenReturnsNotFound()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var command = new MarkAppointmentAsNoShowCommand(appointmentId);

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
    public async Task GivenAppointmentInInvalidState_WhenMarkingAsNoShow_ThenReturnsError()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var appointment = TestDataBuilder.CreateAppointment(id: appointmentId);
        // Cannot mark as no-show if not confirmed
        var command = new MarkAppointmentAsNoShowCommand(appointmentId);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(appointment));

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
    }
}
