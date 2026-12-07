namespace Healthy.Mobile.Core.Localization;

/// <summary>Mémorise le choix de langue (préférence d'interface, pas une donnée personnelle) ; implémentée par l'application avec les préférences MAUI.</summary>
public interface ILanguagePreferenceStore
{
    /// <summary>Langue mémorisée, ou <c>null</c> si aucun choix n'a été fait.</summary>
    string? Load();

    /// <summary>Mémorise la langue choisie.</summary>
    void Save(string language);
}
