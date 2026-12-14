namespace Healthy.Patient.Application.Abstractions;

/// <summary>
/// Port d'administration de l'identité des patients dans Keycloak (D6) : pose l'attribut <c>patient_id</c>, change le nom d'utilisateur et le téléphone, ferme les sessions
/// et supprime un utilisateur du realm <c>patients</c>. Adaptateur HTTP sur l'API d'administration (client <c>healthy-patient-admin</c>), ou simulateur mémoire
/// (<c>Keycloak:Admin:Provider</c>). Les opérations sont idempotentes : rejouées depuis la file d'échec, elles ne produisent pas d'effet supplémentaire.
/// </summary>
public interface IPatientIdentityAdmin
{
    /// <summary>Pose l'attribut <c>patient_id</c> de l'utilisateur.</summary>
    /// <param name="keycloakUserId">Identifiant Keycloak (<c>sub</c>) de l'utilisateur.</param>
    /// <param name="patientId">Identifiant du patient dans Patient.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    /// <exception cref="IdentityAdminException">Utilisateur introuvable ou Keycloak indisponible.</exception>
    Task SetPatientIdAsync(string keycloakUserId, Guid patientId, CancellationToken cancellationToken = default);

    /// <summary>Change le nom d'utilisateur (le téléphone) et l'attribut <c>phone_number</c> de l'utilisateur (RG-080).</summary>
    /// <exception cref="IdentityAdminException">Utilisateur introuvable ou Keycloak indisponible.</exception>
    Task ChangePhoneAsync(string keycloakUserId, string newPhone, CancellationToken cancellationToken = default);

    /// <summary>Ferme toutes les sessions de l'utilisateur (changement de numéro, demande de suppression).</summary>
    /// <exception cref="IdentityAdminException">Utilisateur introuvable ou Keycloak indisponible.</exception>
    Task LogoutAllSessionsAsync(string keycloakUserId, CancellationToken cancellationToken = default);

    /// <summary>Supprime l'utilisateur ; sans effet s'il n'existe plus (rejeu).</summary>
    /// <exception cref="IdentityAdminException">Keycloak indisponible.</exception>
    Task DeleteUserAsync(string keycloakUserId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Échec de l'administration de l'identité (Keycloak indisponible, utilisateur introuvable, réponse inattendue). Transitoire du point de vue du consommateur :
/// le message est repris puis envoyé en file morte. Le message ne contient jamais de secret.
/// </summary>
public sealed class IdentityAdminException : Exception
{
    /// <summary>Crée l'exception avec un message sans secret.</summary>
    public IdentityAdminException(string message)
        : base(message)
    {
    }

    /// <summary>Crée l'exception avec un message sans secret et sa cause.</summary>
    public IdentityAdminException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
