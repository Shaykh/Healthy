using Healthy.Mobile.Core.Authentication;
using Microsoft.Extensions.Options;

namespace Healthy.Mobile.UI.Authentication;

/// <summary>
/// Session mémorisée dans <see cref="SecureStorage"/> (Keystore Android, Keychain iOS) sous la clé <see cref="HealthyAuthOptions.SessionStorageKey"/> de l'application ; le jeton de
/// rafraîchissement n'est jamais écrit ailleurs.
/// </summary>
public sealed class SecureStorageTokenStore : ISecureTokenStore
{
    private readonly string _key;

    public SecureStorageTokenStore(IOptions<HealthyAuthOptions> options)
    {
        _key = options.Value.SessionStorageKey;
    }

    public async Task<StoredSession?> LoadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return StoredSessionSerializer.Deserialize(await SecureStorage.Default.GetAsync(_key));
        }
        catch (Exception)
        {
            // Magasin de clés invalide (restauration, changement de verrouillage) : la valeur est perdue, l'utilisateur se reconnecte par la page Keycloak.
            SecureStorage.Default.Remove(_key);
            return null;
        }
    }

    public Task SaveAsync(StoredSession session, CancellationToken cancellationToken = default) =>
        SecureStorage.Default.SetAsync(_key, StoredSessionSerializer.Serialize(session));

    public Task ClearAsync(CancellationToken cancellationToken = default)
    {
        SecureStorage.Default.Remove(_key);
        return Task.CompletedTask;
    }
}
