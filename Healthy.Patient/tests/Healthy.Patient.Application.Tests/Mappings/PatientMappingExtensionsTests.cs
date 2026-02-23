using Healthy.Patient.Application.Mappings;
using Healthy.Patient.Application.Tests.Helpers;
using Shouldly;

namespace Healthy.Patient.Application.Tests.Mappings;

public class PatientMappingExtensionsTests
{
    [Fact]
    public void GivenPatient_WhenMappingToDto_ThenDtoIsCreatedCorrectly()
    {
        var patient = TestDataBuilder.CreatePatient(
            firstName: "Jane",
            lastName: "Smith",
            dateOfBirth: new DateOnly(1985, 10, 20),
            patientNumber: "PAT-2025-00042",
            email: "jane@example.com",
            phoneNumber: "+1234567890");

        var dto = patient.ToResponse();

        dto.ShouldNotBeNull();
        dto.Id.ShouldBe(patient.Id);
        dto.FirstName.ShouldBe("Jane");
        dto.LastName.ShouldBe("Smith");
        dto.FullName.ShouldBe("Jane Smith");
        dto.DateOfBirth.ShouldBe(new DateOnly(1985, 10, 20));
        dto.PatientNumber.ShouldBe("PAT-2025-00042");
        dto.Email.ShouldBe("jane@example.com");
        dto.PhoneNumber.ShouldBe("+1234567890");
        dto.LastActivityDate.ShouldNotBe(default);
    }

    [Fact]
    public void GivenPatientCollection_WhenMappingToDtos_ThenAllDtosAreCreated()
    {
        var patient1 = TestDataBuilder.CreatePatient(firstName: "Alice", patientNumber: "PAT-2025-00001");
        var patient2 = TestDataBuilder.CreatePatient(firstName: "Bob", patientNumber: "PAT-2025-00002");
        var patients = new[] { patient1, patient2 };

        var dtos = patients.ToResponse();

        dtos.ShouldNotBeNull();
        dtos.Count().ShouldBe(2);
        dtos.First().Id.ShouldBe(patient1.Id);
        dtos.First().FirstName.ShouldBe("Alice");
        dtos.Last().Id.ShouldBe(patient2.Id);
        dtos.Last().FirstName.ShouldBe("Bob");
    }
}
