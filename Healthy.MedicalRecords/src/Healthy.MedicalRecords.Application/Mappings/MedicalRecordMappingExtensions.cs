using Healthy.MedicalRecords.Application.DTOs;
using MedicalRecordAggregate = Healthy.MedicalRecords.Domain.Aggregates.MedicalRecord;

namespace Healthy.MedicalRecords.Application.Mappings;

public static class MedicalRecordMappingExtensions
{
    public static MedicalRecordResponse ToResponse(this MedicalRecordAggregate record)
    {
        return new MedicalRecordResponse
        {
            Id = record.Id,
            PatientId = record.PatientId,
            RecordType = record.RecordType,
            Title = record.Title,
            Content = record.Content,
            RecordDate = record.RecordDate
        };
    }
}
