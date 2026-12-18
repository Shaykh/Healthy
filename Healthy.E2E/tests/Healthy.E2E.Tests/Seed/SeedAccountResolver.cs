namespace Healthy.E2E.Tests.Seed;

/// <summary>Professionnel déjà connu de Staff (résultat de la recherche d'administration par e-mail, tout statut).</summary>
/// <param name="Id">Identifiant du professionnel.</param>
/// <param name="Email">Adresse e-mail du profil.</param>
public sealed record ExistingProfessional(Guid Id, string Email);

/// <summary>Accès du jeu aux comptes : Staff (par l'API de la Gateway) et Keycloak (administration). Doublé dans les tests unitaires.</summary>
public interface ISeedAccountGateway
{
    /// <summary>Professionnels de Staff dont l'e-mail est exactement <paramref name="email"/> (recherche d'administration, quel que soit le statut).</summary>
    Task<IReadOnlyList<ExistingProfessional>> FindProfessionalsByEmailAsync(string email);

    /// <summary>Vrai si le realm <c>professionals</c> porte un compte pour <paramref name="email"/>.</summary>
    Task<bool> KeycloakUserExistsAsync(string email);

    /// <summary>Crée le compte Keycloak du praticien (un compte déjà présent n'est pas une erreur).</summary>
    Task CreateKeycloakUserAsync(SeedProfessional professional);
}

/// <summary>
/// Décide, <b>par l'API de Staff d'abord</b>, si un praticien du jeu existe déjà, avant toute création de compte Keycloak. Un compte Keycloak neuf porte un
/// autre sujet : sans cette lecture, un profil existant serait recréé en double (même e-mail) puis le jeu échouerait sur un praticien déjà suspendu.
/// </summary>
public sealed class SeedAccountResolver
{
    private readonly ISeedAccountGateway _gateway;

    /// <summary>Crée le résolveur sur <paramref name="gateway"/>.</summary>
    public SeedAccountResolver(ISeedAccountGateway gateway) => _gateway = gateway;

    /// <summary>
    /// Prépare le compte du praticien : profil absent (compte Keycloak créé si besoin) ou profil unique avec compte Keycloak (rien à faire).
    /// S'arrête, sans rien créer, si l'état n'est pas rejouable (profil sans compte Keycloak, ou doublons).
    /// </summary>
    /// <exception cref="InvalidOperationException">État à remettre à zéro (voir le runbook, section « Jeu de données de recette »).</exception>
    public async Task EnsureAsync(SeedProfessional professional)
    {
        var existing = await _gateway.FindProfessionalsByEmailAsync(professional.Email);
        var keycloak = await _gateway.KeycloakUserExistsAsync(professional.Email);

        if (existing.Count > 1)
            throw new InvalidOperationException($"{existing.Count} professionals share the e-mail '{professional.Email}' in Staff (duplicates). The dataset cannot be replayed: {ResetHint}");

        if (existing.Count == 1 && !keycloak)
            throw new InvalidOperationException($"The professional '{professional.Email}' exists in Staff but its Keycloak account is missing (Keycloak was reset). A new account would not be linked to the existing profile: {ResetHint}");

        if (existing.Count == 0 && !keycloak)
            await _gateway.CreateKeycloakUserAsync(professional);
    }

    private const string ResetHint = "reset the stack and the seeded data (docs/RUNBOOKS.md, « Jeu de données de recette », section « Remise à zéro »), then run the dataset again.";
}
