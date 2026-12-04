using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Shared.Domain.Common;
using Shouldly;

namespace Healthy.Appointment.Domain.Tests.ValueObjects;

public class AppointmentTimeTests
{
    [Fact]
    public void GivenFutureStartAndEndTime_WhenCreatingAppointmentTime_ThenAppointmentTimeIsCreated()
    {
        // Arrange
        var startTime = DateTime.UtcNow.AddDays(1);
        var endTime = startTime.AddHours(1);

        // Act
        var result = AppointmentTime.Create(startTime, endTime);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.StartTime.ShouldBe(startTime);
        result.Value.EndTime.ShouldBe(endTime);
        result.Value.Duration.ShouldBe(TimeSpan.FromHours(1));
    }

    [Fact]
    public void GivenStartTimeAndDuration_WhenCreatingAppointmentTime_ThenAppointmentTimeIsCreated()
    {
        // Arrange
        var startTime = DateTime.UtcNow.AddDays(1);
        var duration = TimeSpan.FromHours(2);

        // Act
        var result = AppointmentTime.Create(startTime, duration);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.StartTime.ShouldBe(startTime);
        result.Value.EndTime.ShouldBe(startTime.Add(duration));
        result.Value.Duration.ShouldBe(duration);
    }

    [Fact]
    public void GivenStartTimeAfterEndTime_WhenCreatingAppointmentTime_ThenValidationErrorIsReturned()
    {
        // Arrange
        var startTime = DateTime.UtcNow.AddDays(1);
        var endTime = startTime.AddHours(-1);

        // Act
        var result = AppointmentTime.Create(startTime, endTime);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
        result.Error.Message.ShouldContain("Start time must be before end time");
    }

    [Fact]
    public void GivenStartTimeEqualsEndTime_WhenCreatingAppointmentTime_ThenValidationErrorIsReturned()
    {
        // Arrange
        var startTime = DateTime.UtcNow.AddDays(1);
        var endTime = startTime;

        // Act
        var result = AppointmentTime.Create(startTime, endTime);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void GivenPastStartTime_WhenCreatingAppointmentTime_ThenValidationErrorIsReturned()
    {
        // Arrange
        var startTime = DateTime.UtcNow.AddDays(-1);
        var endTime = startTime.AddHours(1);

        // Act
        var result = AppointmentTime.Create(startTime, endTime);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
        result.Error.Message.ShouldContain("cannot be scheduled in the past");
    }

    [Fact]
    public void GivenPastStartTime_WhenCreatingAppointmentTimeWithoutPastValidation_ThenAppointmentTimeIsCreated()
    {
        // Arrange
        var startTime = DateTime.UtcNow.AddDays(-1);
        var endTime = startTime.AddHours(1);

        // Act
        var result = AppointmentTime.CreateWithoutPastValidation(startTime, endTime);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.StartTime.ShouldBe(startTime);
        result.Value.EndTime.ShouldBe(endTime);
    }

    [Fact]
    public void GivenTwoOverlappingAppointmentTimes_WhenCheckingOverlap_ThenOverlapIsDetected()
    {
        // Arrange
        var startTime1 = DateTime.UtcNow.AddDays(1);
        var endTime1 = startTime1.AddHours(1);
        var appointmentTime1Result = AppointmentTime.CreateWithoutPastValidation(startTime1, endTime1);
        var appointmentTime1 = appointmentTime1Result.Value;

        var startTime2 = startTime1.AddMinutes(30);
        var endTime2 = startTime2.AddHours(1);
        var appointmentTime2Result = AppointmentTime.CreateWithoutPastValidation(startTime2, endTime2);
        var appointmentTime2 = appointmentTime2Result.Value;

        // Act
        var overlaps = appointmentTime1.OverlapsWith(appointmentTime2);

        // Assert
        overlaps.ShouldBeTrue();
    }

    [Fact]
    public void GivenTwoNonOverlappingAppointmentTimes_WhenCheckingOverlap_ThenNoOverlapIsDetected()
    {
        // Arrange
        var startTime1 = DateTime.UtcNow.AddDays(1);
        var endTime1 = startTime1.AddHours(1);
        var appointmentTime1Result = AppointmentTime.CreateWithoutPastValidation(startTime1, endTime1);
        var appointmentTime1 = appointmentTime1Result.Value;

        var startTime2 = startTime1.AddHours(2);
        var endTime2 = startTime2.AddHours(1);
        var appointmentTime2Result = AppointmentTime.CreateWithoutPastValidation(startTime2, endTime2);
        var appointmentTime2 = appointmentTime2Result.Value;

        // Act
        var overlaps = appointmentTime1.OverlapsWith(appointmentTime2);

        // Assert
        overlaps.ShouldBeFalse();
    }
}
