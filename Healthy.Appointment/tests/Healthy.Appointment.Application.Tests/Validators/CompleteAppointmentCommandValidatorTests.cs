using Healthy.Appointment.Application.Commands.CompleteAppointment;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Validators;

public class CompleteAppointmentCommandValidatorTests
{
    private readonly CompleteAppointmentCommandValidator _validator;

    public CompleteAppointmentCommandValidatorTests()
    {
        _validator = new CompleteAppointmentCommandValidator();
    }

    [Fact]
    public async Task GivenValidCommand_WhenValidating_ThenNoErrors()
    {
        // Arrange
        var command = new CompleteAppointmentCommand(Guid.NewGuid());

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenEmptyAppointmentId_WhenValidating_ThenHasError()
    {
        // Arrange
        var command = new CompleteAppointmentCommand(Guid.Empty);

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CompleteAppointmentCommand.AppointmentId));
    }
}
