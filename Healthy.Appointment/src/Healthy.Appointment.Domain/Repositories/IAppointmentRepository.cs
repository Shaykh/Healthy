using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Shared.Domain.Common;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Domain.Repositories;

/// <summary>
/// Repository de l'agrégat rendez-vous.
/// </summary>
public interface IAppointmentRepository
{
    /// <summary>
    /// Obtient un rendez-vous par son identifiant.
    /// </summary>
    Task<Result<AppointmentAggregate>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtient tous les rendez-vous d'un patient.
    /// </summary>
    Task<Result<IEnumerable<AppointmentAggregate>>> GetByPatientIdAsync(PatientId patientId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtient tous les rendez-vous d'un membre du personnel.
    /// </summary>
    Task<Result<IEnumerable<AppointmentAggregate>>> GetByStaffIdAsync(StaffId staffId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtient les rendez-vous d'une plage de dates.
    /// </summary>
    Task<Result<IEnumerable<AppointmentAggregate>>> GetByDateRangeAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtient le nombre de rendez-vous d'un membre du personnel pour une année donnée.
    /// </summary>
    Task<Result<int>> GetAppointmentCountByStaffAndYearAsync(StaffId staffId, int year, CancellationToken cancellationToken = default);

    /// <summary>
    /// Indique s'il existe un rendez-vous chevauchant l'horaire donné pour un membre du personnel (les rendez-vous annulés ou en absence et le rendez-vous exclu, s'il est fourni, ne comptent pas).
    /// </summary>
    Task<Result<bool>> HasOverlappingAppointmentAsync(StaffId staffId, AppointmentTime appointmentTime, Guid? excludeAppointmentId = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ajoute un rendez-vous en générant son code automatiquement.
    /// Le code est calculé à partir du nombre de rendez-vous du membre du personnel dans l'année, plus un ; l'ajout n'est enregistré qu'à la validation de l'unité de travail.
    /// </summary>
    /// <param name="appointment">Rendez-vous à ajouter (sans code).</param>
    /// <param name="staffCode">Code du membre du personnel, utilisé pour générer le code.</param>
    /// <param name="dateReference">Date de référence de la génération du code (en général le début du rendez-vous).</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    /// <returns>Le rendez-vous muni de son code, ou une erreur si l'opération a échoué.</returns>
    Task<Result<AppointmentAggregate>> AddWithCodeGenerationAsync(
        AppointmentAggregate appointment,
        string staffCode,
        DateTime dateReference,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Met à jour un rendez-vous existant.
    /// </summary>
    Task<Result> UpdateAsync(AppointmentAggregate appointment, CancellationToken cancellationToken = default);

    /// <summary>
    /// Supprime un rendez-vous.
    /// </summary>
    Task<Result> DeleteAsync(AppointmentAggregate appointment, CancellationToken cancellationToken = default);
}
