using Healthy.Staff.Domain;
using Shouldly;
using StaffAggregate = Healthy.Staff.Domain.Aggregates.Staff;

namespace Healthy.Staff.Application.Tests.Helpers;

public static class TestDataBuilder
{
    public static StaffAggregate CreateStaff(
        string firstName = "John",
        string lastName = "Doe",
        string employeeNumber = "EMP-2025-00001",
        StaffType staffType = StaffType.Medical,
        string role = "Doctor",
        string? department = "Emergency",
        IEnumerable<string>? specialties = null,
        IEnumerable<StaffScheduleEntry>? schedule = null,
        string? email = null,
        string? phoneNumber = null)
    {
        var result = StaffAggregate.Create(firstName, lastName, employeeNumber, staffType, role, department, specialties, schedule, email, phoneNumber);
        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }
}
