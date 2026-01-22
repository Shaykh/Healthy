using Healthy.Appointment.Application.Commands.CreateAppointment;
using Shouldly;

namespace Healthy.Appointment.Application.Tests.Validators;

public class CreateAppointmentCommandValidatorTests
{
    private readonly CreateAppointmentCommandValidator _validator;

    public CreateAppointmentCommandValidatorTests()
    {
        _validator = new CreateAppointmentCommandValidator();
    }

    [Fact]
    public async Task GivenValidCommand_WhenValidating_ThenNoErrors()
    {
        // Arrange
        var command = new CreateAppointmentCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "DOC",
            DateTime.UtcNow.AddDays(1),
            DateTime.UtcNow.AddDays(1).AddHours(1),
            "Notes");

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenEmptyPatientId_WhenValidating_ThenHasError()
    {
        // Arrange
        var command = new CreateAppointmentCommand(
            Guid.Empty,
            Guid.NewGuid(),
            "DOC",
            DateTime.UtcNow.AddDays(1),
            DateTime.UtcNow.AddDays(1).AddHours(1));

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateAppointmentCommand.PatientId));
    }

    [Fact]
    public async Task GivenEmptyStaffId_WhenValidating_ThenHasError()
    {
        // Arrange
        var command = new CreateAppointmentCommand(
            Guid.NewGuid(),
            Guid.Empty,
            "DOC",
            DateTime.UtcNow.AddDays(1),
            DateTime.UtcNow.AddDays(1).AddHours(1));

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateAppointmentCommand.StaffId));
    }

    [Fact]
    public async Task GivenStartTimeInPast_WhenValidating_ThenHasError()
    {
        // Arrange
        var command = new CreateAppointmentCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "DOC",
            DateTime.UtcNow.AddDays(-1),
            DateTime.UtcNow.AddDays(1));

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateAppointmentCommand.StartTime));
    }

    [Fact]
    public async Task GivenEndTimeBeforeStartTime_WhenValidating_ThenHasError()
    {
        // Arrange
        var startTime = DateTime.UtcNow.AddDays(1);
        var command = new CreateAppointmentCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "DOC",
            startTime,
            startTime.AddHours(-1));

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateAppointmentCommand.EndTime));
    }

    [Fact]
    public async Task GivenNotesExceedingMaxLength_WhenValidating_ThenHasError()
    {
        // Arrange
        var longNotes = new string('a', 1001);
        var command = new CreateAppointmentCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "DOC",
            DateTime.UtcNow.AddDays(1),
            DateTime.UtcNow.AddDays(1).AddHours(1),
            longNotes);

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateAppointmentCommand.Notes));
    }

    [Fact]
    public async Task GivenEmptyStaffCode_WhenValidating_ThenHasError()
    {
        // Arrange
        var command = new CreateAppointmentCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            string.Empty,
            DateTime.UtcNow.AddDays(1),
            DateTime.UtcNow.AddDays(1).AddHours(1));

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateAppointmentCommand.StaffCode));
    }

    [Fact]
    public async Task GivenStaffCodeExceedingMaxLength_WhenValidating_ThenHasError()
    {
        // Arrange
        var longStaffCode = new string('a', 11);
        var command = new CreateAppointmentCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            longStaffCode,
            DateTime.UtcNow.AddDays(1),
            DateTime.UtcNow.AddDays(1).AddHours(1));

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateAppointmentCommand.StaffCode));
    }
}
