using Healthy.Shared.Domain.Common;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Domain.Repositories;

/// <summary>
/// Interface du repository de l'agrégat patient.
/// </summary>
public interface IPatientRepository
{
    /// <summary>
    /// Obtient un patient par son identifiant ; une erreur <c>NotFound</c> est renvoyée s'il n'existe pas.
    /// </summary>
    Task<Result<PatientAggregate>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtient un patient par son numéro de patient (<see langword="null"/> s'il n'existe pas).
    /// </summary>
    Task<Result<PatientAggregate?>> GetByPatientNumberAsync(string patientNumber, CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtient une page de patients, avec une recherche facultative.
    /// </summary>
    Task<Result<IEnumerable<PatientAggregate>>> GetAsync(
        string? search = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtient le nombre total de patients correspondant à la recherche facultative.
    /// </summary>
    Task<Result<int>> GetTotalCountAsync(string? search = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retourne le prochain numéro de séquence de patient de l'année donnée : plus grand numéro existant du préfixe <c>PAT-&lt;année&gt;-</c> + 1, ou 1 s'il n'y en a aucun.
    /// Les lignes supprimées logiquement sont prises en compte (l'index unique les couvre encore). Échec <c>Internal</c> si un suffixe n'est pas numérique.
    /// </summary>
    Task<Result<int>> GetNextPatientNumberInYearAsync(int year, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ajoute un patient.
    /// </summary>
    Task<Result<PatientAggregate>> AddAsync(PatientAggregate patient, CancellationToken cancellationToken = default);

    /// <summary>
    /// Met à jour un patient existant.
    /// </summary>
    Task<Result> UpdateAsync(PatientAggregate patient, CancellationToken cancellationToken = default);

    /// <summary>
    /// Supprime un patient (suppression logique).
    /// </summary>
    Task<Result> DeleteAsync(PatientAggregate patient, CancellationToken cancellationToken = default);

    /// <summary>
    /// Vérifie si un numéro de patient existe déjà.
    /// </summary>
    Task<Result<bool>> ExistsByPatientNumberAsync(string patientNumber, Guid? excludePatientId = null, CancellationToken cancellationToken = default);
}
