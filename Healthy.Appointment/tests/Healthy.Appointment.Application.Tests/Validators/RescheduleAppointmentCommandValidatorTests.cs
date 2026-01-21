using Healthy.Appointment.Application.Commands.RescheduleAppointment;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Validators;

public class RescheduleAppointmentCommandValidatorTests
{
    private readonly RescheduleAppointmentCommandValidator _validator;

    public RescheduleAppointmentCommandValidatorTests()
    {
        _validator = new RescheduleAppointmentCommandValidator();
    }

    [Fact]
    public async Task GivenValidCommand_WhenValidating_ThenNoErrors()
    {
        // Arrange
        var command = new RescheduleAppointmentCommand(
            Guid.NewGuid(),
            DateTime.UtcNow.AddDays(2),
            DateTime.UtcNow.AddDays(2).AddHours(1));

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenEmptyAppointmentId_WhenValidating_ThenHasError()
    {
        // Arrange
        var command = new RescheduleAppointmentCommand(
            Guid.Empty,
            DateTime.UtcNow.AddDays(2),
            DateTime.UtcNow.AddDays(2).AddHours(1));

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(RescheduleAppointmentCommand.AppointmentId));
    }

    [Fact]
    public async Task GivenEndTimeBeforeStartTime_WhenValidating_ThenHasError()
    {
        // Arrange
        var startTime = DateTime.UtcNow.AddDays(2);
        var command = new RescheduleAppointmentCommand(
            Guid.NewGuid(),
            startTime,
            startTime.AddHours(-1));

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(RescheduleAppointmentCommand.NewEndTime));
    }
}
