using Healthy.Shared.Domain.Common;
using MedicalRecordAggregate = Healthy.MedicalRecords.Domain.Aggregates.MedicalRecord;

namespace Healthy.MedicalRecords.Domain.Repositories;

public interface IMedicalRecordRepository
{
    Task<Result<MedicalRecordAggregate>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Result<IEnumerable<MedicalRecordAggregate>>> GetByPatientIdAsync(
        Guid patientId,
        string? recordType = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);
    Task<Result<int>> GetTotalCountByPatientIdAsync(Guid patientId, string? recordType = null, CancellationToken cancellationToken = default);
    Task<Result<MedicalRecordAggregate>> AddAsync(MedicalRecordAggregate record, CancellationToken cancellationToken = default);
    Task<Result> UpdateAsync(MedicalRecordAggregate record, CancellationToken cancellationToken = default);
    Task<Result> DeleteAsync(MedicalRecordAggregate record, CancellationToken cancellationToken = default);
}
