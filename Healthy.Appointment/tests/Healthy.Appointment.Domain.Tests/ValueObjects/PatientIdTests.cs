using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Shared.Domain.Common;
using Shouldly;

namespace Healthy.Appointment.Domain.Tests.ValueObjects;

public class PatientIdTests
{
    [Fact]
    public void GivenValidGuid_WhenCreatingPatientId_ThenPatientIdIsCreatedSuccessfully()
    {
        // Arrange
        var guid = Guid.NewGuid();

        // Act
        var result = PatientId.Create(guid);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Value.ShouldBe(guid);
    }

    [Fact]
    public void GivenEmptyGuid_WhenCreatingPatientId_ThenValidationErrorIsReturned()
    {
        // Arrange
        var guid = Guid.Empty;

        // Act
        var result = PatientId.Create(guid);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
        result.Error.Message.ShouldContain("Patient ID cannot be empty");
    }

    [Fact]
    public void GivenNoParameters_WhenCreatingNewPatientId_ThenPatientIdIsCreated()
    {
        // Arrange & Act
        var patientId = PatientId.CreateNew();

        // Assert
        patientId.ShouldNotBeNull();
        patientId.Value.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public void GivenPatientId_WhenImplicitlyConvertingToGuid_ThenGuidIsReturned()
    {
        // Arrange
        var guid = Guid.NewGuid();
        var patientIdResult = PatientId.Create(guid);
        var patientId = patientIdResult.Value;

        // Act
        Guid convertedGuid = patientId;

        // Assert
        convertedGuid.ShouldBe(guid);
    }
}
