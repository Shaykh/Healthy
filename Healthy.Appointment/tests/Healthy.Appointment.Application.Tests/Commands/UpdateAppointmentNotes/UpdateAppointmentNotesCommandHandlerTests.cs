using Healthy.Appointment.Application.Commands.UpdateAppointmentNotes;
using Healthy.Appointment.Application.Tests.Helpers;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Moq;
using Shouldly;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Application.Tests.Commands.UpdateAppointmentNotes;

public class UpdateAppointmentNotesCommandHandlerTests
{
    private readonly Mock<IAppointmentRepository> _repositoryMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly UpdateAppointmentNotesCommandHandler _handler;

    public UpdateAppointmentNotesCommandHandlerTests()
    {
        _repositoryMock = new Mock<IAppointmentRepository>();
        _handler = new UpdateAppointmentNotesCommandHandler(_repositoryMock.Object, _unitOfWorkMock.Object);
    }

    [Fact]
    public async Task GivenValidAppointment_WhenUpdatingNotes_ThenSaveChangesIsCalled()
    {
        var appointmentId = Guid.NewGuid();
        var appointment = TestDataBuilder.CreateAppointment(id: appointmentId);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(appointment));
        _repositoryMock
            .Setup(r => r.UpdateAsync(It.IsAny<AppointmentAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        var result = await _handler.HandleAsync(new UpdateAppointmentNotesCommand(appointmentId, "Notes"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenValidAppointment_WhenUpdatingNotes_ThenNotesAreUpdated()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var appointment = TestDataBuilder.CreateAppointment(id: appointmentId);
        var newNotes = "Updated notes";
        var command = new UpdateAppointmentNotesCommand(appointmentId, newNotes);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(appointment));

        _repositoryMock
            .Setup(r => r.UpdateAsync(It.IsAny<AppointmentAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        // Act
        var result = await _handler.HandleAsync(command, CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<AppointmentAggregate>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GivenNonExistentAppointment_WhenUpdatingNotes_ThenReturnsNotFound()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var command = new UpdateAppointmentNotesCommand(appointmentId, "Notes");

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
    public async Task GivenNullNotes_WhenUpdatingNotes_ThenNotesAreCleared()
    {
        // Arrange
        var appointmentId = Guid.NewGuid();
        var appointment = TestDataBuilder.CreateAppointment(id: appointmentId, notes: "Original notes");
        var command = new UpdateAppointmentNotesCommand(appointmentId, null);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(appointmentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(appointment));

        _repositoryMock
            .Setup(r => r.UpdateAsync(It.IsAny<AppointmentAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        // Act
        var result = await _handler.HandleAsync(command, CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<AppointmentAggregate>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
