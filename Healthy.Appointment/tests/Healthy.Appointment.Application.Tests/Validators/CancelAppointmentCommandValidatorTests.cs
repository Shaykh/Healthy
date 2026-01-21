using Healthy.Appointment.Application.Commands.CancelAppointment;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Validators;

public class CancelAppointmentCommandValidatorTests
{
    private readonly CancelAppointmentCommandValidator _validator;

    public CancelAppointmentCommandValidatorTests()
    {
        _validator = new CancelAppointmentCommandValidator();
    }

    [Fact]
    public async Task GivenValidCommand_WhenValidating_ThenNoErrors()
    {
        // Arrange
        var command = new CancelAppointmentCommand(Guid.NewGuid(), "Cancellation reason");

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenEmptyAppointmentId_WhenValidating_ThenHasError()
    {
        // Arrange
        var command = new CancelAppointmentCommand(Guid.Empty, "Reason");

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CancelAppointmentCommand.AppointmentId));
    }

    [Fact]
    public async Task GivenEmptyReason_WhenValidating_ThenHasError()
    {
        // Arrange
        var command = new CancelAppointmentCommand(Guid.NewGuid(), string.Empty);

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CancelAppointmentCommand.Reason));
    }

    [Fact]
    public async Task GivenReasonExceedingMaxLength_WhenValidating_ThenHasError()
    {
        // Arrange
        var longReason = new string('a', 501);
        var command = new CancelAppointmentCommand(Guid.NewGuid(), longReason);

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CancelAppointmentCommand.Reason));
    }
}
