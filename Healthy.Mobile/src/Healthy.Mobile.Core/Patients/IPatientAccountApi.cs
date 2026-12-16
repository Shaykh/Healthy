namespace Healthy.Mobile.Core.Patients;

/// <summary>
/// Appels de l'application Patient aux API du compte patient (profil, proches, consentements, suppression, communes). Implémentée sur le client
/// d'API généré par <see cref="PatientAccountApi"/> ; les erreurs sont rendues en <see cref="ApiResult"/> (jamais d'exception métier).
/// </summary>
public interface IPatientAccountApi
{
    /// <summary><c>getMyPatientProfile</c> : <c>404</c> (<c>common.route_not_found</c>) tant que le profil n'est pas créé.</summary>
    Task<ApiResult<PatientProfileModel>> GetProfileAsync(CancellationToken cancellationToken = default);

    /// <summary><c>updateMyPatientProfile</c> : crée le profil au premier appel (<c>patient.underage</c> sous 18 ans).</summary>
    Task<ApiResult<PatientProfileModel>> SaveProfileAsync(PatientProfileForm form, CancellationToken cancellationToken = default);

    /// <summary><c>listMyDependents</c>.</summary>
    Task<ApiResult<IReadOnlyList<PatientProfileModel>>> ListDependentsAsync(CancellationToken cancellationToken = default);

    /// <summary><c>addDependent</c>.</summary>
    Task<ApiResult<PatientProfileModel>> AddDependentAsync(DependentForm form, CancellationToken cancellationToken = default);

    /// <summary><c>updateDependent</c> (représentant légal seulement).</summary>
    Task<ApiResult<PatientProfileModel>> UpdateDependentAsync(Guid dependentId, DependentForm form, CancellationToken cancellationToken = default);

    /// <summary><c>removeDependent</c> : retire le lien de l'appelant.</summary>
    Task<ApiResult> RemoveDependentAsync(Guid dependentId, CancellationToken cancellationToken = default);

    /// <summary><c>addDependentGuardian</c> : second responsable désigné par le numéro d'un compte existant.</summary>
    Task<ApiResult<PatientProfileModel>> AddGuardianAsync(Guid dependentId, string phone, bool legalRepresentative, CancellationToken cancellationToken = default);

    /// <summary><c>listMyConsents</c> (<paramref name="patientId"/> : le proche ; absent, soi).</summary>
    Task<ApiResult<ConsentsModel>> GetConsentsAsync(Guid? patientId, CancellationToken cancellationToken = default);

    /// <summary><c>getConsentRequirements</c> (anonyme).</summary>
    Task<ApiResult<IReadOnlyList<ConsentRequirementModel>>> GetConsentRequirementsAsync(CancellationToken cancellationToken = default);

    /// <summary><c>grantConsent</c> (accord ou rétablissement).</summary>
    Task<ApiResult<ConsentModel>> GrantConsentAsync(string kind, string version, Guid? patientId, CancellationToken cancellationToken = default);

    /// <summary><c>revokeConsent</c>.</summary>
    Task<ApiResult<ConsentModel>> RevokeConsentAsync(Guid consentId, CancellationToken cancellationToken = default);

    /// <summary><c>listReferentials</c> (<c>communes</c>).</summary>
    Task<ApiResult<IReadOnlyList<CommuneModel>>> ListCommunesAsync(CancellationToken cancellationToken = default);

    /// <summary><c>requestAccountDeletion</c> : délai de 30 jours, sessions révoquées (D10).</summary>
    Task<ApiResult<DeletionRequestModel>> RequestAccountDeletionAsync(CancellationToken cancellationToken = default);
}
