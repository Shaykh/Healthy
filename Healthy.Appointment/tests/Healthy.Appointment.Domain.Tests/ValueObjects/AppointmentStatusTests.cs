using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Shared.Domain.Common;
using Shouldly;

namespace Healthy.Appointment.Domain.Tests.ValueObjects;

public class AppointmentStatusTests
{
    [Fact]
    public void GivenScheduledString_WhenCreatingAppointmentStatus_ThenScheduledStatusIsReturned()
    {
        // Arrange
        var statusString = "Scheduled";

        // Act
        var result = AppointmentStatus.FromString(statusString);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(AppointmentStatus.Scheduled);
        result.Value.Value.ShouldBe("Scheduled");
    }

    [Fact]
    public void GivenConfirmedString_WhenCreatingAppointmentStatus_ThenConfirmedStatusIsReturned()
    {
        // Arrange
        var statusString = "Confirmed";

        // Act
        var result = AppointmentStatus.FromString(statusString);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(AppointmentStatus.Confirmed);
    }

    [Fact]
    public void GivenCompletedString_WhenCreatingAppointmentStatus_ThenCompletedStatusIsReturned()
    {
        // Arrange
        var statusString = "Completed";

        // Act
        var result = AppointmentStatus.FromString(statusString);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(AppointmentStatus.Completed);
    }

    [Fact]
    public void GivenCancelledString_WhenCreatingAppointmentStatus_ThenCancelledStatusIsReturned()
    {
        // Arrange
        var statusString = "Cancelled";

        // Act
        var result = AppointmentStatus.FromString(statusString);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(AppointmentStatus.Cancelled);
    }

    [Fact]
    public void GivenNoShowString_WhenCreatingAppointmentStatus_ThenNoShowStatusIsReturned()
    {
        // Arrange
        var statusString = "NoShow";

        // Act
        var result = AppointmentStatus.FromString(statusString);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(AppointmentStatus.NoShow);
    }

    [Fact]
    public void GivenInvalidStatusString_WhenCreatingAppointmentStatus_ThenValidationErrorIsReturned()
    {
        // Arrange
        var statusString = "InvalidStatus";

        // Act
        var result = AppointmentStatus.FromString(statusString);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
        result.Error.Message.ShouldContain("Invalid appointment status");
    }

    [Fact]
    public void GivenScheduledStatus_WhenCheckingTransitionToConfirmed_ThenTransitionIsAllowed()
    {
        // Arrange
        var status = AppointmentStatus.Scheduled;

        // Act
        var canTransition = status.CanTransitionTo(AppointmentStatus.Confirmed);

        // Assert
        canTransition.ShouldBeTrue();
    }

    [Fact]
    public void GivenScheduledStatus_WhenCheckingTransitionToCancelled_ThenTransitionIsAllowed()
    {
        // Arrange
        var status = AppointmentStatus.Scheduled;

        // Act
        var canTransition = status.CanTransitionTo(AppointmentStatus.Cancelled);

        // Assert
        canTransition.ShouldBeTrue();
    }

    [Fact]
    public void GivenScheduledStatus_WhenCheckingTransitionToCompleted_ThenTransitionIsNotAllowed()
    {
        // Arrange
        var status = AppointmentStatus.Scheduled;

        // Act
        var canTransition = status.CanTransitionTo(AppointmentStatus.Completed);

        // Assert
        canTransition.ShouldBeFalse();
    }

    [Fact]
    public void GivenConfirmedStatus_WhenCheckingTransitionToCompleted_ThenTransitionIsAllowed()
    {
        // Arrange
        var status = AppointmentStatus.Confirmed;

        // Act
        var canTransition = status.CanTransitionTo(AppointmentStatus.Completed);

        // Assert
        canTransition.ShouldBeTrue();
    }

    [Fact]
    public void GivenConfirmedStatus_WhenCheckingTransitionToCancelled_ThenTransitionIsAllowed()
    {
        // Arrange
        var status = AppointmentStatus.Confirmed;

        // Act
        var canTransition = status.CanTransitionTo(AppointmentStatus.Cancelled);

        // Assert
        canTransition.ShouldBeTrue();
    }

    [Fact]
    public void GivenConfirmedStatus_WhenCheckingTransitionToNoShow_ThenTransitionIsAllowed()
    {
        // Arrange
        var status = AppointmentStatus.Confirmed;

        // Act
        var canTransition = status.CanTransitionTo(AppointmentStatus.NoShow);

        // Assert
        canTransition.ShouldBeTrue();
    }

    [Fact]
    public void GivenCompletedStatus_WhenCheckingTransitionToAnyStatus_ThenTransitionIsNotAllowed()
    {
        // Arrange
        var status = AppointmentStatus.Completed;

        // Act & Assert
        status.CanTransitionTo(AppointmentStatus.Scheduled).ShouldBeFalse();
        status.CanTransitionTo(AppointmentStatus.Confirmed).ShouldBeFalse();
        status.CanTransitionTo(AppointmentStatus.Cancelled).ShouldBeFalse();
        status.CanTransitionTo(AppointmentStatus.NoShow).ShouldBeFalse();
        status.CanTransitionTo(AppointmentStatus.Completed).ShouldBeFalse();
    }

    [Fact]
    public void GivenCancelledStatus_WhenCheckingTransitionToAnyStatus_ThenTransitionIsNotAllowed()
    {
        // Arrange
        var status = AppointmentStatus.Cancelled;

        // Act & Assert
        status.CanTransitionTo(AppointmentStatus.Scheduled).ShouldBeFalse();
        status.CanTransitionTo(AppointmentStatus.Confirmed).ShouldBeFalse();
        status.CanTransitionTo(AppointmentStatus.Completed).ShouldBeFalse();
        status.CanTransitionTo(AppointmentStatus.NoShow).ShouldBeFalse();
    }

    [Fact]
    public void GivenNoShowStatus_WhenCheckingTransitionToAnyStatus_ThenTransitionIsNotAllowed()
    {
        // Arrange
        var status = AppointmentStatus.NoShow;

        // Act & Assert
        status.CanTransitionTo(AppointmentStatus.Scheduled).ShouldBeFalse();
        status.CanTransitionTo(AppointmentStatus.Confirmed).ShouldBeFalse();
        status.CanTransitionTo(AppointmentStatus.Completed).ShouldBeFalse();
        status.CanTransitionTo(AppointmentStatus.Cancelled).ShouldBeFalse();
    }
}
