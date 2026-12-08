using Healthy.Mobile.Core.Authentication;

namespace Healthy.Mobile.Patient.Authentication;

/// <summary>Session mémorisée dans <see cref="SecureStorage"/> (Keystore Android, Keychain iOS) ; le jeton de rafraîchissement n'est jamais écrit ailleurs.</summary>
internal sealed class SecureStorageTokenStore : ISecureTokenStore
{
    private const string Key = "healthy.session";

    public async Task<StoredSession?> LoadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return StoredSessionSerializer.Deserialize(await SecureStorage.Default.GetAsync(Key));
        }
        catch (Exception)
        {
            // Magasin de clés invalide (restauration, changement de verrouillage) : la valeur est perdue, l'utilisateur se reconnecte par OTP.
            SecureStorage.Default.Remove(Key);
            return null;
        }
    }

    public Task SaveAsync(StoredSession session, CancellationToken cancellationToken = default) =>
        SecureStorage.Default.SetAsync(Key, StoredSessionSerializer.Serialize(session));

    public Task ClearAsync(CancellationToken cancellationToken = default)
    {
        SecureStorage.Default.Remove(Key);
        return Task.CompletedTask;
    }
}
