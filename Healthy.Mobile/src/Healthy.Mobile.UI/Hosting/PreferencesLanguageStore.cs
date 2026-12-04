using Healthy.Mobile.Core.Localization;

namespace Healthy.Mobile.UI.Hosting;

/// <summary>Mémorise la langue choisie dans les préférences de l'application (préférence d'interface : aucune donnée personnelle).</summary>
internal sealed class PreferencesLanguageStore : ILanguagePreferenceStore
{
    private const string Key = "language";

    public string? Load() => Preferences.Default.Get<string?>(Key, null);

    public void Save(string language) => Preferences.Default.Set(Key, language);
}
