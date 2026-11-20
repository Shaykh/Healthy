namespace Healthy.Shared.Testing.Web;

/// <summary>
/// Extensions de <see cref="HttpClient"/> pour les tests d'API.
/// </summary>
public static class HttpClientExtensions
{
    /// <summary>
    /// Authentifie les requêtes suivantes du client avec les rôles indiqués, via l'en-tête <see cref="TestAuthenticationHandler.RolesHeader"/>.
    /// Pour rester anonyme (401), ne pas appeler la méthode. Un utilisateur authentifié sans droit se représente par le rôle <c>user</c>.
    /// </summary>
    /// <param name="client">Client de test.</param>
    /// <param name="roles">Rôles de l'utilisateur de test (valeurs de <c>Roles</c>).</param>
    /// <returns>Le même client, pour chaîner les appels.</returns>
    /// <exception cref="ArgumentException">Aucun rôle n'est indiqué (un en-tête vide n'est pas transmis de façon fiable par <see cref="HttpClient"/>).</exception>
    public static HttpClient WithRoles(this HttpClient client, params string[] roles)
    {
        if (roles.Length == 0)
            throw new ArgumentException("At least one role is required; omit the call to stay anonymous.", nameof(roles));

        client.DefaultRequestHeaders.Remove(TestAuthenticationHandler.RolesHeader);
        client.DefaultRequestHeaders.Add(TestAuthenticationHandler.RolesHeader, string.Join(",", roles));
        return client;
    }
}
