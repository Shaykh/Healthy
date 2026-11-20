using Healthy.Shared.Domain.Common;
using Healthy.MedicalRecords.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using MedicalRecordAggregate = Healthy.MedicalRecords.Domain.Aggregates.MedicalRecord;

namespace Healthy.MedicalRecords.Infrastructure.Persistence.Repositories;

public sealed class MedicalRecordRepository(MedicalRecordDbContext context) : IMedicalRecordRepository
{
    private readonly MedicalRecordDbContext _context = context;

    public async Task<Result<MedicalRecordAggregate>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var record = await _context.MedicalRecords
                .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

            if (record == null)
                return Result.Failure<MedicalRecordAggregate>(Error.NotFound("MedicalRecord", id));

            return Result.Success(record);
        }
        catch (Exception ex)
        {
            return Result.Failure<MedicalRecordAggregate>(new Error("Internal", $"Error retrieving record: {ex.Message}"));
        }
    }

    public async Task<Result<bool>> ExistsRegistrationForPatientAsync(Guid patientId, CancellationToken cancellationToken = default)
    {
        try
        {
            // IgnoreQueryFilters : l'index unique ne tient pas compte de la suppression logique.
            var exists = await _context.MedicalRecords
                .IgnoreQueryFilters()
                .AnyAsync(r => r.PatientId == patientId && r.RecordType == "Registration", cancellationToken);

            return Result.Success(exists);
        }
        catch (Exception ex)
        {
            return Result.Failure<bool>(new Error("Internal", $"Error checking registration record: {ex.Message}"));
        }
    }

    public async Task<Result<IEnumerable<MedicalRecordAggregate>>> GetByPatientIdAsync(
        Guid patientId,
        string? recordType = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.MedicalRecords.Where(r => r.PatientId == patientId);

            if (!string.IsNullOrWhiteSpace(recordType))
                query = query.Where(r => r.RecordType == recordType.Trim());

            var items = await query
                .OrderByDescending(r => r.RecordDate)
                .ThenByDescending(r => r.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            return Result.Success<IEnumerable<MedicalRecordAggregate>>(items);
        }
        catch (Exception ex)
        {
            return Result.Failure<IEnumerable<MedicalRecordAggregate>>(new Error("Internal", $"Error retrieving records: {ex.Message}"));
        }
    }

    public async Task<Result<int>> GetTotalCountByPatientIdAsync(Guid patientId, string? recordType = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.MedicalRecords.Where(r => r.PatientId == patientId);

            if (!string.IsNullOrWhiteSpace(recordType))
                query = query.Where(r => r.RecordType == recordType.Trim());

            var count = await query.CountAsync(cancellationToken);
            return Result.Success(count);
        }
        catch (Exception ex)
        {
            return Result.Failure<int>(new Error("Internal", $"Error counting records: {ex.Message}"));
        }
    }

    public async Task<Result<MedicalRecordAggregate>> AddAsync(MedicalRecordAggregate record, CancellationToken cancellationToken = default)
    {
        try
        {
            await _context.MedicalRecords.AddAsync(record, cancellationToken);
            return Result.Success(record);
        }
        catch (Exception ex)
        {
            return Result.Failure<MedicalRecordAggregate>(new Error("Internal", $"Error adding record: {ex.Message}"));
        }
    }

    public Task<Result> UpdateAsync(MedicalRecordAggregate record, CancellationToken cancellationToken = default)
    {
        try
        {
            _context.MedicalRecords.Update(record);
            return Task.FromResult(Result.Success());
        }
        catch (Exception ex)
        {
            return Task.FromResult(Result.Failure(new Error("Internal", $"Error updating record: {ex.Message}")));
        }
    }

    public Task<Result> DeleteAsync(MedicalRecordAggregate record, CancellationToken cancellationToken = default)
    {
        try
        {
            record.Delete();
            _context.MedicalRecords.Update(record);
            return Task.FromResult(Result.Success());
        }
        catch (Exception ex)
        {
            return Task.FromResult(Result.Failure(new Error("Internal", $"Error deleting record: {ex.Message}")));
        }
    }
}
