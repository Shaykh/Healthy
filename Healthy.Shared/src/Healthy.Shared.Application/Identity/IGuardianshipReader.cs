namespace Healthy.Shared.Application.Identity;

/// <summary>
/// Port de lecture des délégations (parent, représentant légal, aidant), relation <c>dependencies</c> du service Patient. L'implémentation par défaut
/// (<c>NoGuardianshipReader</c>) ne connaît aucune délégation jusqu'à l'itération 13 ; un port évite que Shared dépende du service Patient (D9).
/// </summary>
public interface IGuardianshipReader
{
    /// <summary>Indique si le patient <paramref name="guardianPatientId"/> est responsable du patient <paramref name="patientId"/>.</summary>
    /// <param name="guardianPatientId">Identifiant patient de l'utilisateur.</param>
    /// <param name="patientId">Identifiant patient de la personne dont il serait responsable.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    Task<bool> IsGuardianAsync(Guid guardianPatientId, Guid patientId, CancellationToken cancellationToken = default);

    /// <summary>Indique si le patient <paramref name="guardianPatientId"/> est <b>représentant légal</b> (et non simple aidant) du patient <paramref name="patientId"/> (D5, itération 13).</summary>
    /// <param name="guardianPatientId">Identifiant patient de l'utilisateur.</param>
    /// <param name="patientId">Identifiant patient de la personne dont il serait représentant légal.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    Task<bool> IsLegalRepresentativeAsync(Guid guardianPatientId, Guid patientId, CancellationToken cancellationToken = default);
}
