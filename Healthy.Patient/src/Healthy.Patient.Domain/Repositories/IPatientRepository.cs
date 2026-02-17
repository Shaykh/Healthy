using Healthy.Shared.Domain.Common;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Domain.Repositories;

/// <summary>
/// Repository interface for patient aggregate.
/// </summary>
public interface IPatientRepository
{
    /// <summary>
    /// Gets a patient by its ID.
    /// </summary>
    Task<Result<PatientAggregate>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a patient by patient number.
    /// </summary>
    Task<Result<PatientAggregate?>> GetByPatientNumberAsync(string patientNumber, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets patients with optional search and pagination.
    /// </summary>
    Task<Result<IEnumerable<PatientAggregate>>> GetAsync(
        string? search = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the total count of patients matching the optional search.
    /// </summary>
    Task<Result<int>> GetTotalCountAsync(string? search = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the next patient number for a given year (e.g. 2025 -> 1, 2, 3...).
    /// </summary>
    Task<Result<int>> GetNextPatientNumberInYearAsync(int year, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a new patient.
    /// </summary>
    Task<Result<PatientAggregate>> AddAsync(PatientAggregate patient, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates an existing patient.
    /// </summary>
    Task<Result> UpdateAsync(PatientAggregate patient, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a patient (soft delete).
    /// </summary>
    Task<Result> DeleteAsync(PatientAggregate patient, CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks if a patient number already exists.
    /// </summary>
    Task<Result<bool>> ExistsByPatientNumberAsync(string patientNumber, Guid? excludePatientId = null, CancellationToken cancellationToken = default);
}
