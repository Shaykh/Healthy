namespace Healthy.Appointment.Domain.Repositories;

/// <summary>
/// Verrou consultatif par praticien (D5) : sérialise la création et la modification de plages d'un même praticien, quel que soit l'établissement, pour que deux
/// plages concurrentes qui se recoupent ne soient pas toutes deux acceptées. À utiliser en <c>await using</c> : le verrou est libéré à la fin du bloc.
/// </summary>
public interface IProfessionalLock
{
    /// <summary>Attend et prend le verrou du praticien.</summary>
    Task<IAsyncDisposable> AcquireAsync(Guid professionalId, CancellationToken cancellationToken = default);
}
