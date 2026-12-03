using Healthy.MedicalRecords.Domain.Aggregates;
using Healthy.Shared.Domain.Common;
using Shouldly;

namespace Healthy.MedicalRecords.Domain.Tests;

public class MedicalRecordTests
{
    [Fact]
    public void Create_WithValidData_ReturnsSuccess()
    {
        var patientId = Guid.NewGuid();
        var recordDate = DateTime.UtcNow.Date;

        var result = MedicalRecord.Create(patientId, "Diagnosis", "Checkup", "Patient in good health.", recordDate);

        result.IsSuccess.ShouldBeTrue();
        result.Value.PatientId.ShouldBe(patientId);
        result.Value.RecordType.ShouldBe("Diagnosis");
        result.Value.Title.ShouldBe("Checkup");
        result.Value.Content.ShouldBe("Patient in good health.");
        result.Value.RecordDate.ShouldBe(recordDate);
    }

    [Fact]
    public void Create_WithEmptyPatientId_ReturnsFailure()
    {
        var result = MedicalRecord.Create(Guid.Empty, "Diagnosis", "Title", "Content", DateTime.UtcNow.Date);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void Create_WithFutureRecordDate_ReturnsFailure()
    {
        var result = MedicalRecord.Create(Guid.NewGuid(), "Diagnosis", "Title", "Content", DateTime.UtcNow.Date.AddDays(2));

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Validation);
    }

    [Fact]
    public void Update_WithValidData_ReturnsSuccess()
    {
        var patientId = Guid.NewGuid();
        var createResult = MedicalRecord.Create(patientId, "Treatment", "Initial", "Content", DateTime.UtcNow.Date);
        createResult.IsSuccess.ShouldBeTrue();
        var record = createResult.Value;

        var updateResult = record.Update("Updated Title", "Updated content", DateTime.UtcNow.Date.AddDays(-1));

        updateResult.IsSuccess.ShouldBeTrue();
        record.Title.ShouldBe("Updated Title");
        record.Content.ShouldBe("Updated content");
    }
}
