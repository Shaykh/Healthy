using CommunityToolkit.Mvvm.ComponentModel;
using Healthy.Mobile.Core.Localization;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>Écran des paramètres : version de l'application et langue (français par défaut, anglais).</summary>
public sealed class SettingsViewModel : ObservableObject
{
    private readonly ILanguagePreferenceStore _store;
    private string _selectedLanguage;

    /// <summary>Crée le modèle de vue ; la langue initiale est celle mémorisée, sinon le français.</summary>
    public SettingsViewModel(ILanguagePreferenceStore store, string appVersion)
    {
        _store = store;
        AppVersion = appVersion;
        _selectedLanguage = AppLanguage.Normalize(store.Load());
    }

    /// <summary>Déclenché après un changement de langue accepté (l'application reconstruit son interface).</summary>
    public event EventHandler<string>? LanguageChanged;

    /// <summary>Version affichée de l'application.</summary>
    public string AppVersion { get; }

    /// <summary>Langues proposées.</summary>
    public IReadOnlyList<string> Languages => AppLanguage.Supported;

    /// <summary>Langue choisie ; une langue non prise en charge est ignorée.</summary>
    public string SelectedLanguage
    {
        get => _selectedLanguage;
        set
        {
            if (!AppLanguage.IsSupported(value) || value == _selectedLanguage)
            {
                OnPropertyChanged();
                return;
            }

            _selectedLanguage = value;
            AppLanguage.Apply(value);
            _store.Save(value);
            OnPropertyChanged();
            LanguageChanged?.Invoke(this, value);
        }
    }
}
