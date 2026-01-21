using Healthy.Appointment.Application.Commands.MarkAppointmentAsNoShow;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Validators;

public class MarkAppointmentAsNoShowCommandValidatorTests
{
    private readonly MarkAppointmentAsNoShowCommandValidator _validator;

    public MarkAppointmentAsNoShowCommandValidatorTests()
    {
        _validator = new MarkAppointmentAsNoShowCommandValidator();
    }

    [Fact]
    public async Task GivenValidCommand_WhenValidating_ThenNoErrors()
    {
        // Arrange
        var command = new MarkAppointmentAsNoShowCommand(Guid.NewGuid());

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenEmptyAppointmentId_WhenValidating_ThenHasError()
    {
        // Arrange
        var command = new MarkAppointmentAsNoShowCommand(Guid.Empty);

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(MarkAppointmentAsNoShowCommand.AppointmentId));
    }
}
