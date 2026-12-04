using System.Resources;
using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Localization;
using Healthy.Mobile.Core.ViewModels;
using Healthy.Mobile.UI.Localization;
using Healthy.Mobile.UI.Pages;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Mobile.UI.Hosting;

/// <summary>Services communs aux deux applications : traduction, paramètres, options de la Gateway.</summary>
public static class HealthyMobileUiExtensions
{
    /// <summary>
    /// Enregistre le traducteur (ressources de l'application d'abord, puis celles de Core), la langue mémorisée, les pages et les options de la Gateway
    /// (section <see cref="HealthyApiOptions.SectionName"/> de la configuration, URL par défaut de <see cref="HealthyApiOptions"/>).
    /// </summary>
    /// <param name="builder">Constructeur de l'application.</param>
    /// <param name="applicationStrings">Ressources propres à l'application (titre, texte d'accueil).</param>
    public static MauiAppBuilder UseHealthyMobileUi(this MauiAppBuilder builder, ResourceManager applicationStrings)
    {
        var store = new PreferencesLanguageStore();
        AppLanguage.Apply(AppLanguage.Normalize(store.Load()));

        var localizer = new Localizer(applicationStrings, LocalizerSources.Errors, LocalizerSources.Strings);
        UiLocalizer.Current = localizer;

        builder.Services.Configure<HealthyApiOptions>(builder.Configuration.GetSection(HealthyApiOptions.SectionName));
        builder.Services.AddSingleton(localizer);
        builder.Services.AddSingleton<ILanguagePreferenceStore>(store);
        builder.Services.AddSingleton(_ => new SettingsViewModel(store, AppInfo.Current.VersionString));
        builder.Services.AddTransient<HomePage>();
        builder.Services.AddTransient<SettingsPage>();
        return builder;
    }
}
