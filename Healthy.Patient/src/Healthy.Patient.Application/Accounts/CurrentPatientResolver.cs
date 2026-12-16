using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Identity;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Application.Accounts;

/// <summary>
/// Retrouve le patient de l'appelant : par le claim <c>patient_id</c> s'il est présent, sinon par le <c>sub</c> du jeton (cas du premier appel et du jeton pas encore rafraîchi
/// après la création du profil, D6). Renvoie <see langword="null"/> pour un appelant anonyme ou sans profil.
/// </summary>
public sealed class CurrentPatientResolver(ICurrentUser user, IPatientAccountRepository accounts)
{
    /// <summary>Patient de l'appelant, ou <see langword="null"/>.</summary>
    public async Task<PatientAggregate?> ResolveAsync(CancellationToken cancellationToken)
    {
        if (!user.IsAuthenticated)
            return null;

        if (user.PatientId is { } patientId)
            return await accounts.FindAsync(patientId, cancellationToken);

        return user.Subject is { } subject ? await accounts.FindByKeycloakUserIdAsync(subject, cancellationToken) : null;
    }
}
