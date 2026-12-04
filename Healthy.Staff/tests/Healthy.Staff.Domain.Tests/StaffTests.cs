using Healthy.Shared.Domain.Common;
using Healthy.Staff.Domain;
using Shouldly;
using StaffAggregate = Healthy.Staff.Domain.Aggregates.Staff;

namespace Healthy.Staff.Domain.Tests;

/// <summary>
/// Tests de l'agrégat du personnel.
/// </summary>
public class StaffTests
{
    [Fact]
    public void Create_WithValidData_ReturnsSuccess()
    {
        var result = StaffAggregate.Create(
            "John",
            "Doe",
            "EMP-2025-00001",
            StaffType.Medical,
            "Doctor",
            "Emergency",
            new[] { "Cardiology", "Internal Medicine" },
            null,
            "john.doe@example.com",
            "+1234567890");

        result.IsSuccess.ShouldBeTrue();
        result.Value.FirstName.ShouldBe("John");
        result.Value.LastName.ShouldBe("Doe");
        result.Value.FullName.ShouldBe("John Doe");
        result.Value.EmployeeNumber.ShouldBe("EMP-2025-00001");
        result.Value.StaffType.ShouldBe(StaffType.Medical);
        result.Value.Role.ShouldBe("Doctor");
        result.Value.Department.ShouldBe("Emergency");
        result.Value.Specialties.ShouldBe(new[] { "Cardiology", "Internal Medicine" }, ignoreOrder: true);
        result.Value.Email.ShouldBe("john.doe@example.com");
    }

    [Fact]
    public void Create_WithEmptyFirstName_ReturnsFailure()
    {
        var result = StaffAggregate.Create("", "Doe", "EMP-2025-00001", StaffType.Medical, "Doctor", "Emergency", null, null);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void Create_WithEmptyLastName_ReturnsFailure()
    {
        var result = StaffAggregate.Create("John", "", "EMP-2025-00001", StaffType.Medical, "Doctor", "Emergency", null, null);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void Create_WithEmptyEmployeeNumber_ReturnsFailure()
    {
        var result = StaffAggregate.Create("John", "Doe", "", StaffType.Medical, "Doctor", "Emergency", null, null);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void Create_WithEmptyRole_ReturnsFailure()
    {
        var result = StaffAggregate.Create("John", "Doe", "EMP-2025-00001", StaffType.Medical, "", "Emergency", null, null);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void Create_MedicalWithoutDepartment_ReturnsFailure()
    {
        var result = StaffAggregate.Create("John", "Doe", "EMP-2025-00001", StaffType.Medical, "Doctor", null, null, null);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void Update_WithValidData_ReturnsSuccess()
    {
        var createResult = StaffAggregate.Create("John", "Doe", "EMP-2025-00001", StaffType.Medical, "Doctor", "Emergency", null, null);
        createResult.IsSuccess.ShouldBeTrue();
        var staff = createResult.Value;

        var updateResult = staff.Update("Jane", "Smith", StaffType.NonMedical, "Nurse", "Emergency", null, null, "jane@example.com", "+1234567890");

        updateResult.IsSuccess.ShouldBeTrue();
        staff.FirstName.ShouldBe("Jane");
        staff.LastName.ShouldBe("Smith");
        staff.FullName.ShouldBe("Jane Smith");
        staff.StaffType.ShouldBe(StaffType.NonMedical);
        staff.Role.ShouldBe("Nurse");
        staff.Department.ShouldBe("Emergency");
    }

    [Fact]
    public void Update_WithEmptyFirstName_ReturnsFailure()
    {
        var createResult = StaffAggregate.Create("John", "Doe", "EMP-2025-00001", StaffType.Medical, "Doctor", "Emergency", null, null);
        createResult.IsSuccess.ShouldBeTrue();
        var staff = createResult.Value;

        var updateResult = staff.Update("", "Doe", StaffType.Medical, "Doctor", "Emergency", null, null, null, null);

        updateResult.IsFailure.ShouldBeTrue();
        updateResult.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void Update_MedicalWithoutDepartment_ReturnsFailure()
    {
        var createResult = StaffAggregate.Create("John", "Doe", "EMP-2025-00001", StaffType.Medical, "Doctor", "Emergency", null, null);
        createResult.IsSuccess.ShouldBeTrue();
        var staff = createResult.Value;

        var updateResult = staff.Update("John", "Doe", StaffType.Medical, "Doctor", null, null, null, null, null);

        updateResult.IsFailure.ShouldBeTrue();
        updateResult.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void Create_WithInvalidScheduleEntry_ReturnsFailure()
    {
        var invalidEntry = new StaffScheduleEntry { DayOfWeek = 1, StartTime = new TimeOnly(17, 0), EndTime = new TimeOnly(9, 0) };
        var result = StaffAggregate.Create("John", "Doe", "EMP-2025-00001", StaffType.Medical, "Doctor", "Emergency", null, new[] { invalidEntry }, null, null);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void Create_WithValidSchedule_ReturnsSuccess()
    {
        var schedule = new[]
        {
            new StaffScheduleEntry { DayOfWeek = 1, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(17, 0) },
            new StaffScheduleEntry { DayOfWeek = 3, StartTime = new TimeOnly(14, 0), EndTime = new TimeOnly(22, 0) }
        };
        var result = StaffAggregate.Create("John", "Doe", "EMP-2025-00001", StaffType.Medical, "Doctor", "Emergency", null, schedule, null, null);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Schedule.Count.ShouldBe(2);
    }

    [Fact]
    public void FullName_ReturnsFirstNameAndLastName()
    {
        var result = StaffAggregate.Create("Mary", "Johnson", "EMP-2025-00001", StaffType.Medical, "Nurse", "ER", null, null);
        result.IsSuccess.ShouldBeTrue();
        result.Value.FullName.ShouldBe("Mary Johnson");
    }
}
