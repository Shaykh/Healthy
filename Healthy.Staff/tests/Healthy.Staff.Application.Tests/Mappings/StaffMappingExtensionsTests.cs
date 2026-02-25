using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Mappings;
using Healthy.Staff.Application.Tests.Helpers;
using Healthy.Staff.Domain;
using Shouldly;

namespace Healthy.Staff.Application.Tests.Mappings;

public class StaffMappingExtensionsTests
{
    [Fact]
    public void ToResponse_MapsAllProperties()
    {
        var staff = TestDataBuilder.CreateStaff("Jane", "Smith", "EMP-2025-00001", StaffType.NonMedical, "Nurse", "ER", null, null, "jane@test.com", "+1");

        var response = staff.ToResponse();

        response.ShouldNotBeNull();
        response.Id.ShouldBe(staff.Id);
        response.FirstName.ShouldBe("Jane");
        response.LastName.ShouldBe("Smith");
        response.FullName.ShouldBe("Jane Smith");
        response.EmployeeNumber.ShouldBe("EMP-2025-00001");
        response.StaffType.ShouldBe(StaffType.NonMedical);
        response.Role.ShouldBe("Nurse");
        response.Department.ShouldBe("ER");
        response.Schedule.ShouldNotBeNull();
        response.Email.ShouldBe("jane@test.com");
        response.PhoneNumber.ShouldBe("+1");
    }
}
