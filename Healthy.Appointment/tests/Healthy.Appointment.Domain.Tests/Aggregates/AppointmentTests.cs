using Healthy.Appointment.Domain.Events;
using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Shared.Domain.Common;
using Shouldly;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Domain.Tests.Aggregates;

public class AppointmentTests
{
    #region GenerateCode Tests

    [Fact]
    public void GivenStaffCodeAndNumber_WhenGeneratingCode_ThenCodeFollowsPattern()
    {
        // Arrange
        var staffCode = "DOC";
        var numberInYear = 42;
        var dateReference = new DateTime(2025, 6, 15, 0, 0, 0, DateTimeKind.Utc);
        var expectedYear = dateReference.Year % 100;

        // Act
        var code = AppointmentAggregate.GenerateCode(staffCode, numberInYear, dateReference);

        // Assert
        code.ShouldNotBeNullOrEmpty();
        code.ShouldStartWith(expectedYear.ToString("D2"));
        code.ShouldContain(staffCode);
        code.ShouldEndWith(numberInYear.ToString("D4"));
        code.Length.ShouldBe(2 + staffCode.Length + 4); // YY + StaffCode + 4-digit number
    }

    [Fact]
    public void GivenDifferentNumbers_WhenGeneratingCode_ThenCodesAreDifferent()
    {
        // Arrange
        var staffCode = "DOC";
        var dateReference = new DateTime(2025, 6, 15, 0, 0, 0, DateTimeKind.Utc);

        // Act
        var code1 = AppointmentAggregate.GenerateCode(staffCode, 1, dateReference);
        var code2 = AppointmentAggregate.GenerateCode(staffCode, 2, dateReference);

        // Assert
        code1.ShouldNotBe(code2);
    }

    [Fact]
    public void GivenDifferentYears_WhenGeneratingCode_ThenCodesAreDifferent()
    {
        // Arrange
        var staffCode = "DOC";
        var dateReference1 = new DateTime(2025, 6, 15);
        var dateReference2 = new DateTime(2026, 6, 15);

        // Act
        var code1 = AppointmentAggregate.GenerateCode(staffCode, 1, dateReference1);
        var code2 = AppointmentAggregate.GenerateCode(staffCode, 1, dateReference2);

        // Assert
        code1.ShouldNotBe(code2);
        code1.ShouldStartWith("25");
        code2.ShouldStartWith("26");
    }

    #endregion

    #region CreateAsync Tests

    [Fact]
    public async Task GivenValidAppointmentData_WhenCreatingAppointment_ThenAppointmentIsCreatedWithScheduledStatus()
    {
        // Arrange
        var patientId = PatientId.CreateNew();
        var staffId = StaffId.CreateNew();
        var startTime = DateTime.UtcNow.AddDays(1);
        var endTime = startTime.AddHours(1);
        var appointmentTimeResult = AppointmentTime.Create(startTime, endTime);
        var appointmentTime = appointmentTimeResult.Value;
        var notes = "Initial consultation";

        // Act
        var code = AppointmentAggregate.GenerateCode("TEST", 1, startTime);
        var result = await AppointmentAggregate.CreateAsync(patientId, staffId, appointmentTime, code, null, notes);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.PatientId.ShouldBe(patientId);
        result.Value.StaffId.ShouldBe(staffId);
        result.Value.AppointmentTime.ShouldBe(appointmentTime);
        result.Value.Status.ShouldBe(AppointmentStatus.Scheduled);
        result.Value.Notes.ShouldBe(notes);
        result.Value.Code.ShouldBe(code);
        result.Value.Id.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public async Task GivenValidAppointmentData_WhenCreatingAppointment_ThenAppointmentCreatedEventIsRaised()
    {
        // Arrange
        var patientId = PatientId.CreateNew();
        var staffId = StaffId.CreateNew();
        var startTime = DateTime.UtcNow.AddDays(1);
        var endTime = startTime.AddHours(1);
        var appointmentTimeResult = AppointmentTime.Create(startTime, endTime);
        var appointmentTime = appointmentTimeResult.Value;
        var code = AppointmentAggregate.GenerateCode("TEST", 1, startTime);

        // Act
        var result = await AppointmentAggregate.CreateAsync(patientId, staffId, appointmentTime, code);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var appointment = result.Value;
        var domainEvents = appointment.DomainEvents.ToList();
        domainEvents.Count.ShouldBe(1);
        domainEvents[0].ShouldBeOfType<AppointmentCreatedEvent>();

        var createdEvent = (AppointmentCreatedEvent)domainEvents[0];
        createdEvent.AppointmentId.ShouldBe(appointment.Id);
        createdEvent.PatientId.ShouldBe(patientId);
        createdEvent.StaffId.ShouldBe(staffId);
        createdEvent.AppointmentTime.ShouldBe(appointmentTime);
    }

    [Fact]
    public async Task GivenNoConflictChecker_WhenCreatingAppointment_ThenAppointmentIsCreated()
    {
        // Arrange
        var patientId = PatientId.CreateNew();
        var staffId = StaffId.CreateNew();
        var startTime = DateTime.UtcNow.AddDays(1);
        var endTime = startTime.AddHours(1);
        var appointmentTimeResult = AppointmentTime.Create(startTime, endTime);
        var appointmentTime = appointmentTimeResult.Value;

        // Act
        var code = AppointmentAggregate.GenerateCode("TEST", 1, startTime);
        var result = await AppointmentAggregate.CreateAsync(patientId, staffId, appointmentTime, code, null);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
    }

    [Fact]
    public async Task GivenConflictExists_WhenCreatingAppointment_ThenConflictErrorIsReturned()
    {
        // Arrange
        var patientId = PatientId.CreateNew();
        var staffId = StaffId.CreateNew();
        var startTime = DateTime.UtcNow.AddDays(1);
        var endTime = startTime.AddHours(1);
        var appointmentTimeResult = AppointmentTime.Create(startTime, endTime);
        var appointmentTime = appointmentTimeResult.Value;

        Func<StaffId, AppointmentTime, Task<Result<bool>>> conflictChecker = async (sid, time) =>
        {
            await Task.CompletedTask;
            return Result.Success(true); // Conflict exists
        };

        // Act
        var code = AppointmentAggregate.GenerateCode("TEST", 1, startTime);
        var result = await AppointmentAggregate.CreateAsync(patientId, staffId, appointmentTime, code, conflictChecker);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Conflict);
        result.Error.Message.ShouldContain("conflicts with existing appointment");
    }

    [Fact]
    public async Task GivenConflictCheckerFails_WhenCreatingAppointment_ThenCheckerErrorIsReturned()
    {
        // Arrange
        var patientId = PatientId.CreateNew();
        var staffId = StaffId.CreateNew();
        var startTime = DateTime.UtcNow.AddDays(1);
        var endTime = startTime.AddHours(1);
        var appointmentTimeResult = AppointmentTime.Create(startTime, endTime);
        var appointmentTime = appointmentTimeResult.Value;

        var expectedError = Error.NotFound("Staff", staffId.Value);
        Func<StaffId, AppointmentTime, Task<Result<bool>>> conflictChecker = async (sid, time) =>
        {
            await Task.CompletedTask;
            return Result.Failure<bool>(expectedError);
        };

        // Act
        var code = AppointmentAggregate.GenerateCode("TEST", 1, startTime);
        var result = await AppointmentAggregate.CreateAsync(patientId, staffId, appointmentTime, code, conflictChecker);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe(expectedError.Code);
        result.Error.Message.ShouldBe(expectedError.Message);
    }

    [Fact]
    public async Task GivenNoConflict_WhenCreatingAppointment_ThenAppointmentIsCreated()
    {
        // Arrange
        var patientId = PatientId.CreateNew();
        var staffId = StaffId.CreateNew();
        var startTime = DateTime.UtcNow.AddDays(1);
        var endTime = startTime.AddHours(1);
        var appointmentTimeResult = AppointmentTime.Create(startTime, endTime);
        var appointmentTime = appointmentTimeResult.Value;

        Func<StaffId, AppointmentTime, Task<Result<bool>>> conflictChecker = async (sid, time) =>
        {
            await Task.CompletedTask;
            return Result.Success(false); // No conflict
        };

        // Act
        var code = AppointmentAggregate.GenerateCode("TEST", 1, startTime);
        var result = await AppointmentAggregate.CreateAsync(patientId, staffId, appointmentTime, code, conflictChecker);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
    }

    #endregion

    #region Confirm Tests

    [Fact]
    public async Task GivenScheduledAppointment_WhenConfirming_ThenAppointmentStatusIsConfirmed()
    {
        // Arrange
        var appointment = await CreateScheduledAppointment();

        // Act
        var result = appointment.Confirm();

        // Assert
        result.IsSuccess.ShouldBeTrue();
        appointment.Status.ShouldBe(AppointmentStatus.Confirmed);
    }

    [Fact]
    public async Task GivenScheduledAppointment_WhenConfirming_ThenAppointmentConfirmedEventIsRaised()
    {
        // Arrange
        var appointment = await CreateScheduledAppointment();
        appointment.ClearDomainEvents();

        // Act
        var result = appointment.Confirm();

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var domainEvents = appointment.DomainEvents.ToList();
        domainEvents.Count.ShouldBe(1);
        domainEvents[0].ShouldBeOfType<AppointmentConfirmedEvent>();

        var confirmedEvent = (AppointmentConfirmedEvent)domainEvents[0];
        confirmedEvent.AppointmentId.ShouldBe(appointment.Id);
        confirmedEvent.PatientId.ShouldBe(appointment.PatientId.Value);
    }

    [Fact]
    public async Task GivenCancelledAppointment_WhenConfirming_ThenInvalidOperationErrorIsReturned()
    {
        // Arrange
        var appointment = await CreateScheduledAppointment();
        appointment.Cancel("Test cancellation");

        // Act
        var result = appointment.Confirm();

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.InvalidOperation);
        result.Error.Message.ShouldContain("Cannot confirm appointment");
    }

    [Fact]
    public async Task GivenCompletedAppointment_WhenConfirming_ThenInvalidOperationErrorIsReturned()
    {
        // Arrange
        var appointment = await CreateScheduledAppointment();
        appointment.Confirm();
        appointment.Complete();

        // Act
        var result = appointment.Confirm();

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.InvalidOperation);
    }

    #endregion

    #region Cancel Tests

    [Fact]
    public async Task GivenScheduledAppointment_WhenCancelling_ThenAppointmentStatusIsCancelled()
    {
        // Arrange
        var appointment = await CreateScheduledAppointment();
        var cancellationReason = "Patient requested cancellation";

        // Act
        var result = appointment.Cancel(cancellationReason);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        appointment.Status.ShouldBe(AppointmentStatus.Cancelled);
        appointment.CancellationReason.ShouldBe(cancellationReason);
    }

    [Fact]
    public async Task GivenScheduledAppointment_WhenCancelling_ThenAppointmentCancelledEventIsRaised()
    {
        // Arrange
        var appointment = await CreateScheduledAppointment();
        appointment.ClearDomainEvents();
        var cancellationReason = "Patient requested cancellation";

        // Act
        var result = appointment.Cancel(cancellationReason);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var domainEvents = appointment.DomainEvents.ToList();
        domainEvents.Count.ShouldBe(1);
        domainEvents[0].ShouldBeOfType<AppointmentCancelledEvent>();

        var cancelledEvent = (AppointmentCancelledEvent)domainEvents[0];
        cancelledEvent.AppointmentId.ShouldBe(appointment.Id);
        cancelledEvent.PatientId.ShouldBe(appointment.PatientId.Value);
        cancelledEvent.Reason.ShouldBe(cancellationReason);
    }

    [Fact]
    public async Task GivenEmptyCancellationReason_WhenCancelling_ThenValidationErrorIsReturned()
    {
        // Arrange
        var appointment = await CreateScheduledAppointment();

        // Act
        var result = appointment.Cancel("");

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
        result.Error.Message.ShouldContain("Cancellation reason is required");
    }

    [Fact]
    public async Task GivenWhitespaceCancellationReason_WhenCancelling_ThenValidationErrorIsReturned()
    {
        // Arrange
        var appointment = await CreateScheduledAppointment();

        // Act
        var result = appointment.Cancel("   ");

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public async Task GivenAlreadyCancelledAppointment_WhenCancelling_ThenInvalidOperationErrorIsReturned()
    {
        // Arrange
        var appointment = await CreateScheduledAppointment();
        appointment.Cancel("First cancellation");

        // Act
        var result = appointment.Cancel("Second cancellation");

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.InvalidOperation);
    }

    [Fact]
    public async Task GivenCompletedAppointment_WhenCancelling_ThenInvalidOperationErrorIsReturned()
    {
        // Arrange
        var appointment = await CreateScheduledAppointment();
        appointment.Confirm();
        appointment.Complete();

        // Act
        var result = appointment.Cancel("Cannot cancel completed");

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.InvalidOperation);
    }

    #endregion

    #region Reschedule Tests

    [Fact]
    public async Task GivenScheduledAppointment_WhenRescheduling_ThenAppointmentTimeIsUpdated()
    {
        // Arrange
        var appointment = await CreateScheduledAppointment();
        var oldAppointmentTime = appointment.AppointmentTime;
        var newStartTime = DateTime.UtcNow.AddDays(2);
        var newEndTime = newStartTime.AddHours(1);
        var newAppointmentTimeResult = AppointmentTime.CreateWithoutPastValidation(newStartTime, newEndTime);
        var newAppointmentTime = newAppointmentTimeResult.Value;

        // Act
        var result = appointment.Reschedule(newAppointmentTime);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        appointment.AppointmentTime.ShouldBe(newAppointmentTime);
        appointment.AppointmentTime.ShouldNotBe(oldAppointmentTime);
    }

    [Fact]
    public async Task GivenScheduledAppointment_WhenRescheduling_ThenAppointmentRescheduledEventIsRaised()
    {
        // Arrange
        var appointment = await CreateScheduledAppointment();
        appointment.ClearDomainEvents();
        var oldAppointmentTime = appointment.AppointmentTime;
        var newStartTime = DateTime.UtcNow.AddDays(2);
        var newEndTime = newStartTime.AddHours(1);
        var newAppointmentTimeResult = AppointmentTime.CreateWithoutPastValidation(newStartTime, newEndTime);
        var newAppointmentTime = newAppointmentTimeResult.Value;

        // Act
        var result = appointment.Reschedule(newAppointmentTime);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var domainEvents = appointment.DomainEvents.ToList();
        domainEvents.Count.ShouldBe(1);
        domainEvents[0].ShouldBeOfType<AppointmentRescheduledEvent>();

        var rescheduledEvent = (AppointmentRescheduledEvent)domainEvents[0];
        rescheduledEvent.AppointmentId.ShouldBe(appointment.Id);
        rescheduledEvent.PatientId.ShouldBe(appointment.PatientId.Value);
        rescheduledEvent.OldAppointmentTime.ShouldBe(oldAppointmentTime);
        rescheduledEvent.NewAppointmentTime.ShouldBe(newAppointmentTime);
    }

    [Fact]
    public async Task GivenCancelledAppointment_WhenRescheduling_ThenInvalidOperationErrorIsReturned()
    {
        // Arrange
        var appointment = await CreateScheduledAppointment();
        appointment.Cancel("Test cancellation");
        var newStartTime = DateTime.UtcNow.AddDays(2);
        var newEndTime = newStartTime.AddHours(1);
        var newAppointmentTimeResult = AppointmentTime.CreateWithoutPastValidation(newStartTime, newEndTime);
        var newAppointmentTime = newAppointmentTimeResult.Value;

        // Act
        var result = appointment.Reschedule(newAppointmentTime);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.InvalidOperation);
        result.Error.Message.ShouldContain("Cannot reschedule a cancelled appointment");
    }

    [Fact]
    public async Task GivenCompletedAppointment_WhenRescheduling_ThenInvalidOperationErrorIsReturned()
    {
        // Arrange
        var appointment = await CreateScheduledAppointment();
        appointment.Confirm();
        appointment.Complete();
        var newStartTime = DateTime.UtcNow.AddDays(2);
        var newEndTime = newStartTime.AddHours(1);
        var newAppointmentTimeResult = AppointmentTime.CreateWithoutPastValidation(newStartTime, newEndTime);
        var newAppointmentTime = newAppointmentTimeResult.Value;

        // Act
        var result = appointment.Reschedule(newAppointmentTime);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.InvalidOperation);
        result.Error.Message.ShouldContain("Cannot reschedule a completed appointment");
    }

    [Fact]
    public async Task GivenConfirmedAppointment_WhenRescheduling_ThenAppointmentTimeIsUpdated()
    {
        // Arrange
        var appointment = await CreateScheduledAppointment();
        appointment.Confirm();
        var newStartTime = DateTime.UtcNow.AddDays(2);
        var newEndTime = newStartTime.AddHours(1);
        var newAppointmentTimeResult = AppointmentTime.CreateWithoutPastValidation(newStartTime, newEndTime);
        var newAppointmentTime = newAppointmentTimeResult.Value;

        // Act
        var result = appointment.Reschedule(newAppointmentTime);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        appointment.AppointmentTime.ShouldBe(newAppointmentTime);
    }

    #endregion

    #region Complete Tests

    [Fact]
    public async Task GivenConfirmedAppointment_WhenCompleting_ThenAppointmentStatusIsCompleted()
    {
        // Arrange
        var appointment = await CreateConfirmedAppointment();

        // Act
        var result = appointment.Complete();

        // Assert
        result.IsSuccess.ShouldBeTrue();
        appointment.Status.ShouldBe(AppointmentStatus.Completed);
    }

    [Fact]
    public async Task GivenConfirmedAppointment_WhenCompleting_ThenAppointmentCompletedEventIsRaised()
    {
        // Arrange
        var appointment = await CreateConfirmedAppointment();
        appointment.ClearDomainEvents();

        // Act
        var result = appointment.Complete();

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var domainEvents = appointment.DomainEvents.ToList();
        domainEvents.Count.ShouldBe(1);
        domainEvents[0].ShouldBeOfType<AppointmentCompletedEvent>();

        var completedEvent = (AppointmentCompletedEvent)domainEvents[0];
        completedEvent.AppointmentId.ShouldBe(appointment.Id);
        completedEvent.PatientId.ShouldBe(appointment.PatientId.Value);
    }

    [Fact]
    public async Task GivenScheduledAppointment_WhenCompleting_ThenInvalidOperationErrorIsReturned()
    {
        // Arrange
        var appointment = await CreateScheduledAppointment();

        // Act
        var result = appointment.Complete();

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.InvalidOperation);
        result.Error.Message.ShouldContain("Cannot complete appointment");
    }

    [Fact]
    public async Task GivenCancelledAppointment_WhenCompleting_ThenInvalidOperationErrorIsReturned()
    {
        // Arrange
        var appointment = await CreateScheduledAppointment();
        appointment.Cancel("Test cancellation");

        // Act
        var result = appointment.Complete();

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.InvalidOperation);
    }

    [Fact]
    public async Task GivenAlreadyCompletedAppointment_WhenCompleting_ThenInvalidOperationErrorIsReturned()
    {
        // Arrange
        var appointment = await CreateConfirmedAppointment();
        appointment.Complete();

        // Act
        var result = appointment.Complete();

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.InvalidOperation);
    }

    #endregion

    #region MarkAsNoShow Tests

    [Fact]
    public async Task GivenConfirmedAppointment_WhenMarkingAsNoShow_ThenAppointmentStatusIsNoShow()
    {
        // Arrange
        var appointment = await CreateConfirmedAppointment();

        // Act
        var result = appointment.MarkAsNoShow();

        // Assert
        result.IsSuccess.ShouldBeTrue();
        appointment.Status.ShouldBe(AppointmentStatus.NoShow);
    }

    [Fact]
    public async Task GivenConfirmedAppointment_WhenMarkingAsNoShow_ThenAppointmentNoShowEventIsRaised()
    {
        // Arrange
        var appointment = await CreateConfirmedAppointment();
        appointment.ClearDomainEvents();

        // Act
        var result = appointment.MarkAsNoShow();

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var domainEvents = appointment.DomainEvents.ToList();
        domainEvents.Count.ShouldBe(1);
        domainEvents[0].ShouldBeOfType<AppointmentNoShowEvent>();

        var noShowEvent = (AppointmentNoShowEvent)domainEvents[0];
        noShowEvent.AppointmentId.ShouldBe(appointment.Id);
        noShowEvent.PatientId.ShouldBe(appointment.PatientId.Value);
    }

    [Fact]
    public async Task GivenScheduledAppointment_WhenMarkingAsNoShow_ThenInvalidOperationErrorIsReturned()
    {
        // Arrange
        var appointment = await CreateScheduledAppointment();

        // Act
        var result = appointment.MarkAsNoShow();

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.InvalidOperation);
        result.Error.Message.ShouldContain("Cannot mark appointment");
    }

    [Fact]
    public async Task GivenCancelledAppointment_WhenMarkingAsNoShow_ThenInvalidOperationErrorIsReturned()
    {
        // Arrange
        var appointment = await CreateScheduledAppointment();
        appointment.Cancel("Test cancellation");

        // Act
        var result = appointment.MarkAsNoShow();

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.InvalidOperation);
    }

    [Fact]
    public async Task GivenCompletedAppointment_WhenMarkingAsNoShow_ThenInvalidOperationErrorIsReturned()
    {
        // Arrange
        var appointment = await CreateConfirmedAppointment();
        appointment.Complete();

        // Act
        var result = appointment.MarkAsNoShow();

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.InvalidOperation);
    }

    #endregion

    #region UpdateNotes Tests

    [Fact]
    public async Task GivenAppointmentWithNotes_WhenUpdatingNotes_ThenNotesAreUpdated()
    {
        // Arrange
        var appointment = await CreateScheduledAppointment();
        var newNotes = "Updated consultation notes";

        // Act
        appointment.UpdateNotes(newNotes);

        // Assert
        appointment.Notes.ShouldBe(newNotes);
    }

    [Fact]
    public async Task GivenAppointmentWithNotes_WhenClearingNotes_ThenNotesAreNull()
    {
        // Arrange
        var appointment = await CreateScheduledAppointment();
        appointment.UpdateNotes("Initial notes");

        // Act
        appointment.UpdateNotes(null);

        // Assert
        appointment.Notes.ShouldBeNull();
    }

    #endregion

    #region OverlapsWith Tests

    [Fact]
    public async Task GivenAppointment_WhenCheckingOverlapsWithOtherTime_ThenOverlapIsDetected()
    {
        // Arrange
        var appointment = await CreateScheduledAppointment();
        var otherStartTime = appointment.AppointmentTime.StartTime.AddMinutes(30);
        var otherEndTime = otherStartTime.AddHours(1);
        var otherAppointmentTimeResult = AppointmentTime.CreateWithoutPastValidation(otherStartTime, otherEndTime);
        var otherAppointmentTime = otherAppointmentTimeResult.Value;

        // Act
        var overlaps = appointment.OverlapsWith(otherAppointmentTime);

        // Assert
        overlaps.ShouldBeTrue();
    }

    #endregion

    #region Helper Methods

    private static async Task<AppointmentAggregate> CreateScheduledAppointment()
    {
        var patientId = PatientId.CreateNew();
        var staffId = StaffId.CreateNew();
        var startTime = DateTime.UtcNow.AddDays(1);
        var endTime = startTime.AddHours(1);
        var appointmentTimeResult = AppointmentTime.Create(startTime, endTime);
        var appointmentTime = appointmentTimeResult.Value;
        var code = AppointmentAggregate.GenerateCode("TEST", 1, startTime);

        var result = await AppointmentAggregate.CreateAsync(patientId, staffId, appointmentTime, code);
        return result.Value;
    }

    private static async Task<AppointmentAggregate> CreateConfirmedAppointment()
    {
        var appointment = await CreateScheduledAppointment();
        appointment.Confirm();
        return appointment;
    }

    #endregion
}
