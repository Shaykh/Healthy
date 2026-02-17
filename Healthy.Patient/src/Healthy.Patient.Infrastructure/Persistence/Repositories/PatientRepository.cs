using Healthy.Shared.Domain.Common;
using Healthy.Patient.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Infrastructure.Persistence.Repositories;

/// <summary>
/// Entity Framework Core implementation of the patient repository.
/// </summary>
public sealed class PatientRepository(PatientDbContext context) : IPatientRepository
{
    private readonly PatientDbContext _context = context;

    public async Task<Result<PatientAggregate>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var patient = await _context.Patients
                .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

            if (patient == null)
                return Result.Failure<PatientAggregate>(Error.NotFound("Patient", id));

            return Result.Success(patient);
        }
        catch (Exception ex)
        {
            return Result.Failure<PatientAggregate>(new Error("Internal", $"Error retrieving patient: {ex.Message}"));
        }
    }

    public async Task<Result<PatientAggregate?>> GetByPatientNumberAsync(string patientNumber, CancellationToken cancellationToken = default)
    {
        try
        {
            var patient = await _context.Patients
                .FirstOrDefaultAsync(p => p.PatientNumber == patientNumber, cancellationToken);

            return Result.Success<PatientAggregate?>(patient);
        }
        catch (Exception ex)
        {
            return Result.Failure<PatientAggregate?>(new Error("Internal", $"Error retrieving patient: {ex.Message}"));
        }
    }

    public async Task<Result<IEnumerable<PatientAggregate>>> GetAsync(
        string? search = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.Patients.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(p =>
                    p.FirstName.ToLower().Contains(term) ||
                    p.LastName.ToLower().Contains(term) ||
                    (p.PatientNumber != null && p.PatientNumber.ToLower().Contains(term)) ||
                    (p.Email != null && p.Email.ToLower().Contains(term)));
            }

            var patients = await query
                .OrderBy(p => p.LastName)
                .ThenBy(p => p.FirstName)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            return Result.Success<IEnumerable<PatientAggregate>>(patients);
        }
        catch (Exception ex)
        {
            return Result.Failure<IEnumerable<PatientAggregate>>(new Error("Internal", $"Error retrieving patients: {ex.Message}"));
        }
    }

    public async Task<Result<int>> GetTotalCountAsync(string? search = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.Patients.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(p =>
                    p.FirstName.ToLower().Contains(term) ||
                    p.LastName.ToLower().Contains(term) ||
                    (p.PatientNumber != null && p.PatientNumber.ToLower().Contains(term)) ||
                    (p.Email != null && p.Email.ToLower().Contains(term)));
            }

            var count = await query.CountAsync(cancellationToken);
            return Result.Success(count);
        }
        catch (Exception ex)
        {
            return Result.Failure<int>(new Error("Internal", $"Error counting patients: {ex.Message}"));
        }
    }

    public async Task<Result<int>> GetNextPatientNumberInYearAsync(int year, CancellationToken cancellationToken = default)
    {
        try
        {
            var prefix = $"PAT-{year}-";
            var count = await _context.Patients
                .Where(p => p.PatientNumber.StartsWith(prefix))
                .CountAsync(cancellationToken);

            return Result.Success(count + 1);
        }
        catch (Exception ex)
        {
            return Result.Failure<int>(new Error("Internal", $"Error getting next patient number: {ex.Message}"));
        }
    }

    public async Task<Result<PatientAggregate>> AddAsync(PatientAggregate patient, CancellationToken cancellationToken = default)
    {
        try
        {
            await _context.Patients.AddAsync(patient, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);
            return Result.Success(patient);
        }
        catch (DbUpdateException ex)
        {
            return Result.Failure<PatientAggregate>(Error.Conflict($"Error adding patient: {ex.Message}"));
        }
        catch (Exception ex)
        {
            return Result.Failure<PatientAggregate>(new Error("Internal", $"Error adding patient: {ex.Message}"));
        }
    }

    public async Task<Result> UpdateAsync(PatientAggregate patient, CancellationToken cancellationToken = default)
    {
        try
        {
            _context.Patients.Update(patient);
            await _context.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException ex)
        {
            return Result.Failure(Error.Conflict($"Concurrency conflict updating patient: {ex.Message}"));
        }
        catch (DbUpdateException ex)
        {
            return Result.Failure(Error.Conflict($"Error updating patient: {ex.Message}"));
        }
        catch (Exception ex)
        {
            return Result.Failure(new Error("Internal", $"Error updating patient: {ex.Message}"));
        }
    }

    public async Task<Result> DeleteAsync(PatientAggregate patient, CancellationToken cancellationToken = default)
    {
        try
        {
            patient.Delete();
            _context.Patients.Update(patient);
            await _context.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateException ex)
        {
            return Result.Failure(Error.Conflict($"Error deleting patient: {ex.Message}"));
        }
        catch (Exception ex)
        {
            return Result.Failure(new Error("Internal", $"Error deleting patient: {ex.Message}"));
        }
    }

    public async Task<Result<bool>> ExistsByPatientNumberAsync(string patientNumber, Guid? excludePatientId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.Patients.Where(p => p.PatientNumber == patientNumber);
            if (excludePatientId.HasValue)
                query = query.Where(p => p.Id != excludePatientId.Value);

            var exists = await query.AnyAsync(cancellationToken);
            return Result.Success(exists);
        }
        catch (Exception ex)
        {
            return Result.Failure<bool>(new Error("Internal", $"Error checking patient number: {ex.Message}"));
        }
    }
}
