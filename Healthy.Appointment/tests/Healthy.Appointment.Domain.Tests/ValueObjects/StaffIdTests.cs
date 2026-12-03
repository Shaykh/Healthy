using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Shared.Domain.Common;
using Shouldly;

namespace Healthy.Appointment.Domain.Tests.ValueObjects;

public class StaffIdTests
{
    [Fact]
    public void GivenValidGuid_WhenCreatingStaffId_ThenStaffIdIsCreatedSuccessfully()
    {
        // Arrange
        var guid = Guid.NewGuid();

        // Act
        var result = StaffId.Create(guid);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Value.ShouldBe(guid);
    }

    [Fact]
    public void GivenEmptyGuid_WhenCreatingStaffId_ThenValidationErrorIsReturned()
    {
        // Arrange
        var guid = Guid.Empty;

        // Act
        var result = StaffId.Create(guid);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
        result.Error.Message.ShouldContain("Staff ID cannot be empty");
    }

    [Fact]
    public void GivenNoParameters_WhenCreatingNewStaffId_ThenStaffIdIsCreated()
    {
        // Arrange & Act
        var staffId = StaffId.CreateNew();

        // Assert
        staffId.ShouldNotBeNull();
        staffId.Value.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public void GivenStaffId_WhenImplicitlyConvertingToGuid_ThenGuidIsReturned()
    {
        // Arrange
        var guid = Guid.NewGuid();
        var staffIdResult = StaffId.Create(guid);
        var staffId = staffIdResult.Value;

        // Act
        Guid convertedGuid = staffId;

        // Assert
        convertedGuid.ShouldBe(guid);
    }
}
