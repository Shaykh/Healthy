using Healthy.Shared.Domain.Common;
using Healthy.Staff.Domain;
using StaffAggregate = Healthy.Staff.Domain.Aggregates.Staff;

namespace Healthy.Staff.Domain.Repositories;

/// <summary>
/// Interface du repository de l'agrégat du personnel.
/// </summary>
public interface IStaffRepository
{
    Task<Result<StaffAggregate>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Result<StaffAggregate?>> GetByEmployeeNumberAsync(string employeeNumber, CancellationToken cancellationToken = default);

    Task<Result<IEnumerable<StaffAggregate>>> GetAsync(
        string? search = null,
        StaffType? staffType = null,
        string? role = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    Task<Result<int>> GetTotalCountAsync(string? search = null, StaffType? staffType = null, string? role = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retourne le prochain numéro de séquence d'employé de l'année donnée : plus grand numéro existant du préfixe <c>EMP-&lt;année&gt;-</c> + 1, ou 1 s'il n'y en a aucun.
    /// Les lignes supprimées logiquement sont prises en compte (l'index unique les couvre encore). Échec <c>Internal</c> si un suffixe n'est pas numérique.
    /// </summary>
    Task<Result<int>> GetNextEmployeeNumberInYearAsync(int year, CancellationToken cancellationToken = default);

    Task<Result<StaffAggregate>> AddAsync(StaffAggregate staff, CancellationToken cancellationToken = default);

    Task<Result> UpdateAsync(StaffAggregate staff, CancellationToken cancellationToken = default);

    Task<Result> DeleteAsync(StaffAggregate staff, CancellationToken cancellationToken = default);

    Task<Result<bool>> ExistsByEmployeeNumberAsync(string employeeNumber, Guid? excludeStaffId = null, CancellationToken cancellationToken = default);
}
