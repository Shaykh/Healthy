using Healthy.Shared.Domain.Common;
using Shouldly;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Domain.Tests;

/// <summary>
/// Tests de l'agrégat patient.
/// </summary>
public class PatientTests
{
    [Fact]
    public void Create_WithValidData_ReturnsSuccess()
    {
        var result = PatientAggregate.Create(
            "John",
            "Doe",
            new DateOnly(1990, 5, 15),
            "PAT-2025-00001",
            "john.doe@example.com",
            "+1234567890");

        result.IsSuccess.ShouldBeTrue();
        result.Value.FirstName.ShouldBe("John");
        result.Value.LastName.ShouldBe("Doe");
        result.Value.FullName.ShouldBe("John Doe");
        result.Value.PatientNumber.ShouldBe("PAT-2025-00001");
        result.Value.Email.ShouldBe("john.doe@example.com");
    }

    [Fact]
    public void Create_WithEmptyFirstName_ReturnsFailure()
    {
        var result = PatientAggregate.Create(
            "",
            "Doe",
            new DateOnly(1990, 5, 15),
            "PAT-2025-00001");

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void Create_WithEmptyLastName_ReturnsFailure()
    {
        var result = PatientAggregate.Create(
            "John",
            "",
            new DateOnly(1990, 5, 15),
            "PAT-2025-00001");

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void Create_WithEmptyPatientNumber_ReturnsFailure()
    {
        var result = PatientAggregate.Create(
            "John",
            "Doe",
            new DateOnly(1990, 5, 15),
            "");

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void Update_WithValidData_ReturnsSuccess()
    {
        var createResult = PatientAggregate.Create(
            "John",
            "Doe",
            new DateOnly(1990, 5, 15),
            "PAT-2025-00001");
        createResult.IsSuccess.ShouldBeTrue();
        var patient = createResult.Value;

        var updateResult = patient.Update(
            "Jane",
            "Smith",
            new DateOnly(1992, 3, 10),
            "jane@example.com",
            "+1234567890");

        updateResult.IsSuccess.ShouldBeTrue();
        patient.FirstName.ShouldBe("Jane");
        patient.LastName.ShouldBe("Smith");
        patient.FullName.ShouldBe("Jane Smith");
        patient.Email.ShouldBe("jane@example.com");
        patient.PhoneNumber.ShouldBe("+1234567890");
    }

    [Fact]
    public void Update_WithEmptyFirstName_ReturnsFailure()
    {
        var createResult = PatientAggregate.Create(
            "John",
            "Doe",
            new DateOnly(1990, 5, 15),
            "PAT-2025-00001");
        createResult.IsSuccess.ShouldBeTrue();
        var patient = createResult.Value;

        var updateResult = patient.Update("", "Doe", patient.DateOfBirth);

        updateResult.IsFailure.ShouldBeTrue();
        updateResult.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void Update_WithEmptyLastName_ReturnsFailure()
    {
        var createResult = PatientAggregate.Create(
            "John",
            "Doe",
            new DateOnly(1990, 5, 15),
            "PAT-2025-00001");
        createResult.IsSuccess.ShouldBeTrue();
        var patient = createResult.Value;

        var updateResult = patient.Update("John", "", patient.DateOfBirth);

        updateResult.IsFailure.ShouldBeTrue();
        updateResult.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void FullName_ReturnsFirstNameAndLastName()
    {
        var result = PatientAggregate.Create(
            "Mary",
            "Johnson",
            new DateOnly(1985, 1, 1),
            "PAT-2025-00001");
        result.IsSuccess.ShouldBeTrue();
        result.Value.FullName.ShouldBe("Mary Johnson");
    }
}
