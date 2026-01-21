using Healthy.Appointment.Application.Commands.UpdateAppointmentNotes;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Validators;

public class UpdateAppointmentNotesCommandValidatorTests
{
    private readonly UpdateAppointmentNotesCommandValidator _validator;

    public UpdateAppointmentNotesCommandValidatorTests()
    {
        _validator = new UpdateAppointmentNotesCommandValidator();
    }

    [Fact]
    public async Task GivenValidCommand_WhenValidating_ThenNoErrors()
    {
        // Arrange
        var command = new UpdateAppointmentNotesCommand(Guid.NewGuid(), "Notes");

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenEmptyAppointmentId_WhenValidating_ThenHasError()
    {
        // Arrange
        var command = new UpdateAppointmentNotesCommand(Guid.Empty, "Notes");

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateAppointmentNotesCommand.AppointmentId));
    }

    [Fact]
    public async Task GivenNotesExceedingMaxLength_WhenValidating_ThenHasError()
    {
        // Arrange
        var longNotes = new string('a', 1001);
        var command = new UpdateAppointmentNotesCommand(Guid.NewGuid(), longNotes);

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateAppointmentNotesCommand.Notes));
    }

    [Fact]
    public async Task GivenNullNotes_WhenValidating_ThenNoError()
    {
        // Arrange
        var command = new UpdateAppointmentNotesCommand(Guid.NewGuid(), null);

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.ShouldBeTrue();
    }
}
