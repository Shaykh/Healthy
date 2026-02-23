using Healthy.MedicalRecords.Domain.Aggregates;
using Shouldly;

namespace Healthy.MedicalRecords.Application.Tests.Helpers;

public static class TestDataBuilder
{
    public static MedicalRecord CreateRecord(
        Guid? patientId = null,
        string recordType = "Diagnosis",
        string title = "Test Record",
        string content = "Content",
        DateTime? recordDate = null)
    {
        var result = MedicalRecord.Create(
            patientId ?? Guid.NewGuid(),
            recordType,
            title,
            content,
            recordDate ?? DateTime.UtcNow.Date);
        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }
}
