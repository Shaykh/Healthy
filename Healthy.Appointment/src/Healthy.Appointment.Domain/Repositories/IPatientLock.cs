namespace Healthy.Appointment.Domain.Repositories;

/// <summary>
/// Verrou consultatif par patient (D4) : sérialise les réservations d'un même patient pour que la limite de trois rendez-vous futurs avec un praticien (RG-035) tienne sous
/// concurrence. À utiliser en <c>await using</c> ; la contrainte d'exclusion <c>appointments_patient_no_overlap</c> reste la garantie du chevauchement.
/// </summary>
public interface IPatientLock
{
    /// <summary>Attend et prend le verrou du patient.</summary>
    Task<IAsyncDisposable> AcquireAsync(Guid patientId, CancellationToken cancellationToken = default);
}
