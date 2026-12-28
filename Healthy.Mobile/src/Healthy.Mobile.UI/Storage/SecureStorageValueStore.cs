using Healthy.Mobile.Core.Appointments;

namespace Healthy.Mobile.UI.Storage;

/// <summary>Valeur gardée dans <see cref="SecureStorage"/> (Keystore Android, Keychain iOS) ; les erreurs sont traitées par l'appelant dans Core.</summary>
public sealed class SecureStorageValueStore : ISecureValueStore
{
    private readonly string _key;

    /// <summary>Crée le stockage sous une clé.</summary>
    public SecureStorageValueStore(string key) => _key = key;

    /// <inheritdoc />
    public Task<string?> GetAsync() => SecureStorage.Default.GetAsync(_key);

    /// <inheritdoc />
    public Task SetAsync(string value) => SecureStorage.Default.SetAsync(_key, value);

    /// <inheritdoc />
    public void Remove() => SecureStorage.Default.Remove(_key);
}
