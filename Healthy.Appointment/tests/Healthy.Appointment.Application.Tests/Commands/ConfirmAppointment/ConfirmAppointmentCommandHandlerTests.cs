using Healthy.Appointment.Application.Commands.ConfirmAppointment;
using Healthy.Appointment.Application.Tests.Helpers;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;
using Moq;
using Shouldly;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Application.Tests.Commands.ConfirmAppointment;

public class ConfirmAppointmentCommandHandlerTests
{
    private readonly Mock<IAppointmentRepository> _repositoryMock;
    private readonly Mock<IDomainEventDispatcher> _eventDispatcherMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly ConfirmAppointmentCommandHandler _handler;

    public ConfirmAppointmentCommandHandlerTests()
    {
        _repositoryMock = new Mock<IAppointmentRepository>();
        _eventDispatcherMock = new Mock<IDomainEventDispatcher>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _handler = new ConfirmAppointmentCommandHandler(_repositoryMock.Object, _eventDispatcherMock.Object, _unitOfWorkMock.Object);
    }

    [Fact]
    public async Task GivenValidAppointment_WhenConfirming_ThenAppointmentIsConfirmed()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var appointment = TestDataBuilder.CreateAppointment(id: appointmentId);
        var command = new ConfirmAppointmentCommand(appointmentId);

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
    public async Task GivenNonExistentAppointment_WhenConfirming_ThenReturnsNotFound()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var command = new ConfirmAppointmentCommand(appointmentId);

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
    public async Task GivenAppointmentInInvalidState_WhenConfirming_ThenReturnsError()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var appointment = TestDataBuilder.CreateAppointment(id: appointmentId);
        // Transition to Completed state (cannot confirm a completed appointment)
        appointment.Confirm(); // Confirm first (Scheduled -> Confirmed)
        appointment.Complete(); // Then complete (Confirmed -> Completed)
        var command = new ConfirmAppointmentCommand(appointmentId);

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
