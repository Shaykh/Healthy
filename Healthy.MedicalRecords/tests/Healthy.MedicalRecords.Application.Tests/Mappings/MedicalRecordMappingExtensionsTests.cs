using Healthy.MedicalRecords.Application.Mappings;
using Healthy.MedicalRecords.Application.Tests.Helpers;
using Shouldly;

namespace Healthy.MedicalRecords.Application.Tests.Mappings;

public class MedicalRecordMappingExtensionsTests
{
    [Fact]
    public void ToResponse_MapsAllProperties()
    {
        var record = TestDataBuilder.CreateRecord(
            recordType: "Diagnosis",
            title: "Checkup",
            content: "Patient in good health.");
        var recordDate = record.RecordDate;

        var response = record.ToResponse();

        response.Id.ShouldBe(record.Id);
        response.PatientId.ShouldBe(record.PatientId);
        response.RecordType.ShouldBe("Diagnosis");
        response.Title.ShouldBe("Checkup");
        response.Content.ShouldBe("Patient in good health.");
        response.RecordDate.ShouldBe(recordDate);
    }
}
