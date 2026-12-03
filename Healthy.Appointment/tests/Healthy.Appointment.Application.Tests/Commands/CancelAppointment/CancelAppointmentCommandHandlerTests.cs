using Healthy.Appointment.Application.Commands.CancelAppointment;
using Healthy.Appointment.Application.Tests.Helpers;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;
using Moq;
using Shouldly;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Application.Tests.Commands.CancelAppointment;

public class CancelAppointmentCommandHandlerTests
{
    private readonly Mock<IAppointmentRepository> _repositoryMock;
    private readonly Mock<IDomainEventDispatcher> _eventDispatcherMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly CancelAppointmentCommandHandler _handler;

    public CancelAppointmentCommandHandlerTests()
    {
        _repositoryMock = new Mock<IAppointmentRepository>();
        _eventDispatcherMock = new Mock<IDomainEventDispatcher>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _handler = new CancelAppointmentCommandHandler(_repositoryMock.Object, _eventDispatcherMock.Object, _unitOfWorkMock.Object);
    }

    [Fact]
    public async Task GivenValidAppointment_WhenCancelling_ThenAppointmentIsCancelled()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var appointment = TestDataBuilder.CreateAppointment(id: appointmentId);
        var reason = "Patient requested cancellation";
        var command = new CancelAppointmentCommand(appointmentId, reason);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(appointment));

        _repositoryMock
            .Setup(r => r.UpdateAsync(It.IsAny<AppointmentAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        _eventDispatcherMock
            .Setup(e => e.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        var result = await _handler.HandleAsync(command, CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<AppointmentAggregate>(), It.IsAny<CancellationToken>()), Times.Once);
        _eventDispatcherMock.Verify(e => e.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenNonExistentAppointment_WhenCancelling_ThenReturnsNotFound()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var command = new CancelAppointmentCommand(appointmentId, "Reason");

        _repositoryMock
            .Setup(r => r.GetByIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<AppointmentAggregate>(Error.NotFound("Appointment", appointmentId)));

        // Act
        var result = await _handler.HandleAsync(command, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }

    [Fact]
    public async Task GivenAppointmentInInvalidState_WhenCancelling_ThenReturnsError()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var appointment = TestDataBuilder.CreateAppointment(id: appointmentId);
        // Transition to Completed state (cannot cancel a completed appointment)
        appointment.Confirm(); // Confirm first (Scheduled -> Confirmed)
        appointment.Complete(); // Then complete (Confirmed -> Completed)
        var command = new CancelAppointmentCommand(appointmentId, "Reason");

        _repositoryMock
            .Setup(r => r.GetByIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(appointment));

        // Act
        var result = await _handler.HandleAsync(command, CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.InvalidOperation);
    }
}
