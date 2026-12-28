namespace Healthy.Staff.Application.Abstractions;

/// <summary>
/// Port d'administration de l'identité des professionnels dans Keycloak (D7) : pose les attributs <c>professional_id</c> et <c>establishments</c> et le rôle technique
/// <c>mfa_required</c> d'un utilisateur du realm <c>professionals</c>. Adaptateur HTTP sur l'API d'administration, ou simulateur mémoire (<c>Keycloak:Admin:Provider</c>).
/// Les trois opérations sont idempotentes : elles écrivent une valeur complète, jamais un delta.
/// </summary>
public interface IProfessionalIdentityAdmin
{
    /// <summary>Pose l'attribut <c>professional_id</c> de l'utilisateur.</summary>
    /// <param name="keycloakUserId">Identifiant Keycloak (<c>sub</c>) de l'utilisateur.</param>
    /// <param name="professionalId">Identifiant du professionnel dans Staff.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    /// <exception cref="IdentityAdminException">Utilisateur introuvable ou Keycloak indisponible.</exception>
    Task SetProfessionalIdAsync(string keycloakUserId, Guid professionalId, CancellationToken cancellationToken = default);

    /// <summary>Remplace l'attribut <c>establishments</c> (JSON <c>[{"id","roles"}]</c>) par la liste complète donnée ; une liste vide l'efface.</summary>
    /// <exception cref="IdentityAdminException">Utilisateur introuvable ou Keycloak indisponible.</exception>
    Task SetEstablishmentsAsync(string keycloakUserId, IReadOnlyList<IdentityEstablishment> establishments, CancellationToken cancellationToken = default);

    /// <summary>
    /// Attribue (<paramref name="required"/> vrai) ou retire (faux) le rôle de realm <c>mfa_required</c> de l'utilisateur. Au passage de « non exigé » à « exigé », et là
    /// seulement, les sessions du compte sont fermées : une session ouverte sans second facteur ne doit pas rester valable. Une fermeture échouée est refaite au rejeu.
    /// </summary>
    /// <exception cref="IdentityAdminException">Utilisateur ou rôle introuvable, ou Keycloak indisponible.</exception>
    Task SetMfaRequiredAsync(string keycloakUserId, bool required, CancellationToken cancellationToken = default);
}

/// <summary>Appartenance active d'un professionnel, telle qu'écrite dans l'attribut <c>establishments</c> : établissement et rôles.</summary>
/// <param name="Id">Identifiant de l'établissement.</param>
/// <param name="Roles">Rôles détenus dans l'établissement.</param>
public sealed record IdentityEstablishment(Guid Id, IReadOnlyList<string> Roles);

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
