using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Establishments;

namespace Healthy.Mobile.Pro.Services;

/// <summary>Stockage clé-valeur de l'appareil sur les préférences MAUI (dernier agenda lu : identifiants et horaires seulement).</summary>
internal sealed class PreferencesKeyValueStore : IKeyValueStore
{
    /// <inheritdoc />
    public string? Get(string key) => Preferences.Default.Get<string?>(key, null);

    /// <inheritdoc />
    public void Set(string key, string value) => Preferences.Default.Set(key, value);

    /// <inheritdoc />
    public void Remove(string key) => Preferences.Default.Remove(key);
}

/// <summary>Établissement actif mémorisé dans les préférences : un identifiant, aucune donnée personnelle.</summary>
internal sealed class PreferencesActiveEstablishmentStore : IActiveEstablishmentStore
{
    private const string Key = "pro.active_establishment";

    /// <inheritdoc />
    public Guid? Load() => Guid.TryParse(Preferences.Default.Get<string?>(Key, null), out var id) ? id : null;

    /// <inheritdoc />
    public void Save(Guid establishmentId) => Preferences.Default.Set(Key, establishmentId.ToString());

    /// <inheritdoc />
    public void Clear() => Preferences.Default.Remove(Key);
}
