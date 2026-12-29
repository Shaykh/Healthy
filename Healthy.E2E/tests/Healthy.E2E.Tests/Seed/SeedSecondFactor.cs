namespace Healthy.E2E.Tests.Seed;

/// <summary>
/// Le jeu se connecte par mot de passe seul (client de test) : un compte qui a enregistré un second facteur est refusé par Keycloak avec « Invalid user
/// credentials ». Le jeu s'arrête avant toute écriture avec un message qui dit quoi faire ; le second facteur n'est ni contourné ni retiré par le jeu (D19).
/// </summary>
public static class SeedSecondFactor
{
    private static readonly string[] SecondFactorTypes = ["otp", "webauthn", "webauthn-passwordless"];

    /// <summary>Lève si l'un des comptes a un second facteur.</summary>
    /// <param name="emails">Comptes auxquels le jeu se connecte à chaque passage.</param>
    /// <param name="credentialTypes">Types d'identifiants Keycloak du compte ; liste vide pour un compte absent.</param>
    /// <exception cref="InvalidOperationException">Au moins un compte a un second facteur.</exception>
    public static async Task EnsureNoneAsync(IEnumerable<string> emails, Func<string, Task<IReadOnlyList<string>>> credentialTypes)
    {
        var enrolled = new List<string>();
        foreach (var email in emails)
        {
            if ((await credentialTypes(email)).Any(type => SecondFactorTypes.Contains(type, StringComparer.Ordinal)))
                enrolled.Add(email);
        }

        if (enrolled.Count > 0)
            throw new InvalidOperationException(
                $"The dataset signs in with the password only and these accounts have a second factor: {string.Join(", ", enrolled)}. " +
                "Remove their 'otp' or passkey credential in the Keycloak console (realm professionals, Users, account, Credentials), then run the dataset again; " +
                "it will be enrolled again at the next sign-in.");
    }
}
