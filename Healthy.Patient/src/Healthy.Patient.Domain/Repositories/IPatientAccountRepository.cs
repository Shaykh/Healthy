using Healthy.Patient.Domain.Accounts;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Domain.Repositories;

/// <summary>
/// Dépôt du compte patient (itération 13, D6) : recherche par compte d'identité ou téléphone, couvertures, liens de responsabilité et demandes de suppression.
/// Complète <see cref="IPatientRepository"/> (routes héritées), qui reste inchangé. Les couvertures et les demandes de suppression sont sous RLS par <c>app.patient_id</c> :
/// l'appelant les lit et les écrit sous le contexte du patient concerné.
/// </summary>
public interface IPatientAccountRepository
{
    /// <summary>Patient chargé par identifiant (suivi par le contexte), ou <see langword="null"/>.</summary>
    Task<PatientAggregate?> FindAsync(Guid patientId, CancellationToken cancellationToken = default);

    /// <summary>Titulaire du compte d'identité <paramref name="keycloakUserId"/> (<c>sub</c>), ou <see langword="null"/>.</summary>
    Task<PatientAggregate?> FindByKeycloakUserIdAsync(string keycloakUserId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Identifiant du compte qui occupe le téléphone (identité liée, statut différent de <c>deleted</c> : actif ou en attente de suppression, REV-13-005) dont le téléphone est <paramref name="phone"/>, ou <see langword="null"/> (RG-001). La recherche passe par la fonction
    /// <c>patient_find_active_account_by_phone</c> (<c>SECURITY DEFINER</c>) : <c>Patients</c> est sous RLS et l'appelant ne voit pas la fiche d'un autre compte ; <b>seul l'identifiant</b> est renvoyé.
    /// </summary>
    Task<Guid?> FindActiveAccountIdByPhoneAsync(string phone, CancellationToken cancellationToken = default);

    /// <summary>Indique si un autre compte non supprimé (actif ou en attente de suppression) que <paramref name="exceptPatientId"/> porte déjà ce téléphone (US-018 critère 3) ; même fonction SQL que <see cref="FindActiveAccountIdByPhoneAsync"/>.</summary>
    Task<bool> IsPhoneUsedByAnotherActiveAccountAsync(string phone, Guid exceptPatientId, CancellationToken cancellationToken = default);

    /// <summary>Numéro de patient suivant (<c>PAT-AAAA-NNNNN</c>), par le compteur annuel de <see cref="IPatientRepository"/>.</summary>
    Task<string> NextPatientNumberAsync(int year, CancellationToken cancellationToken = default);

    /// <summary>Ajoute un patient (personne à charge ou titulaire de compte).</summary>
    Task AddAsync(PatientAggregate patient, CancellationToken cancellationToken = default);

    /// <summary>Couvertures du patient.</summary>
    Task<IReadOnlyList<Coverage>> GetCoveragesAsync(Guid patientId, CancellationToken cancellationToken = default);

    /// <summary>Remplace l'ensemble des couvertures du patient (déclaration complète).</summary>
    Task ReplaceCoveragesAsync(Guid patientId, IReadOnlyList<Coverage> coverages, CancellationToken cancellationToken = default);

    /// <summary>Liens dont <paramref name="guardianPatientId"/> est le responsable.</summary>
    Task<IReadOnlyList<Dependency>> GetDependenciesOfGuardianAsync(Guid guardianPatientId, CancellationToken cancellationToken = default);

    /// <summary>Liens de responsabilité (au plus 2) de la personne à charge.</summary>
    Task<IReadOnlyList<Dependency>> GetGuardiansOfAsync(Guid dependentPatientId, CancellationToken cancellationToken = default);

    /// <summary>Lien entre le responsable et la personne, ou <see langword="null"/>.</summary>
    Task<Dependency?> FindDependencyAsync(Guid guardianPatientId, Guid dependentPatientId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute un lien de responsabilité.</summary>
    Task AddDependencyAsync(Dependency dependency, CancellationToken cancellationToken = default);

    /// <summary>Retire un lien de responsabilité (la personne n'est pas supprimée).</summary>
    void RemoveDependency(Dependency dependency);

    /// <summary>Patients (identifiants) dont une personne à charge n'a que ce représentant légal (RG-007).</summary>
    Task<bool> IsSoleLegalRepresentativeOfAnyDependentAsync(Guid guardianPatientId, CancellationToken cancellationToken = default);

    /// <summary>Demande de suppression ouverte (ni annulée ni exécutée) du patient, ou <see langword="null"/>.</summary>
    Task<DeletionRequest?> FindOpenDeletionRequestAsync(Guid patientId, CancellationToken cancellationToken = default);

    /// <summary>Dernière demande de suppression exécutée du patient, ou <see langword="null"/>.</summary>
    Task<DeletionRequest?> FindExecutedDeletionRequestAsync(Guid patientId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute une demande de suppression.</summary>
    Task AddDeletionRequestAsync(DeletionRequest request, CancellationToken cancellationToken = default);
}
