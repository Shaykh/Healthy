namespace Healthy.Mobile.Core.Patients;

/// <summary>Étape d'inscription où se trouve le compte connecté.</summary>
public enum RegistrationStage
{
    /// <summary>Aucun profil (404) : l'inscription commence au profil.</summary>
    NeedsProfile,

    /// <summary>Profil créé mais consentements jamais accordés : retour à l'étape des consentements.</summary>
    NeedsConsents,

    /// <summary>Inscription terminée.</summary>
    Complete,

    /// <summary>Indéterminé (serveur injoignable ou erreur) : aucune redirection.</summary>
    Unknown,
}

/// <summary>
/// Détecte une inscription interrompue (D4, RG-009) : après la connexion et à l'ouverture des pages du compte, un profil sans aucun
/// consentement <c>terms_of_use</c> ni <c>data_processing</c> dans l'historique (retirés compris) ramène à l'étape des consentements.
/// Un consentement retiré après l'inscription ne redirige pas (règle du web).
/// </summary>
public sealed class RegistrationGate
{
    private static readonly string[] InitialKinds = ["terms_of_use", "data_processing"];

    private readonly IPatientAccountApi _api;

    /// <summary>Crée le service.</summary>
    public RegistrationGate(IPatientAccountApi api) => _api = api;

    /// <summary>Évalue l'étape d'inscription du compte connecté.</summary>
    public async Task<RegistrationStage> EvaluateAsync(CancellationToken cancellationToken = default)
    {
        var profile = await _api.GetProfileAsync(cancellationToken);
        if (profile.Problem is { Status: 404 })
        {
            return RegistrationStage.NeedsProfile;
        }

        if (!profile.IsSuccess)
        {
            return RegistrationStage.Unknown;
        }

        var consents = await _api.GetConsentsAsync(null, cancellationToken);
        if (!consents.IsSuccess || consents.Value is null)
        {
            return RegistrationStage.Unknown;
        }

        return consents.Value.Items.Any(c => InitialKinds.Contains(c.Kind))
            ? RegistrationStage.Complete
            : RegistrationStage.NeedsConsents;
    }
}
