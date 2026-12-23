using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.ViewModels;
using Healthy.Mobile.Patient.Pages;
using Healthy.Mobile.Patient.Resources.Strings;
using Healthy.Mobile.Patient.Services;
using Healthy.Mobile.Patient.Storage;
using Healthy.Mobile.UI.Authentication;
using Healthy.Mobile.UI.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp.Views.Maui.Controls.Hosting;

namespace Healthy.Mobile.Patient;

/// <summary>Point d'entrée MAUI de l'application Patient.</summary>
public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            // Surface de dessin SkiaSharp des cartes Mapsui (D12) : sans elle, la première carte affichée arrête l'application (ANO-14-11).
            .UseSkiaSharp()
            .UseHealthyDesignSystem()
            .UseHealthyMobileUi(AppStrings.ResourceManager);

        // Connexion (D12) : session de l'application, client OIDC, stockage sécurisé, déverrouillage de l'appareil.
        builder.Services.Configure<HealthyAuthOptions>(builder.Configuration.GetSection(HealthyAuthOptions.SectionName));
        builder.Services.AddHttpClient(OidcAuthenticationService.HttpClientName);
        builder.Services.AddSingleton<ISecureTokenStore, SecureStorageTokenStore>();
        builder.Services.AddSingleton<IAuthenticationService, OidcAuthenticationService>();
        builder.Services.AddSingleton<IDeviceUnlock, BiometricDeviceUnlock>();
        builder.Services.AddSingleton<SessionService>();
        builder.Services.AddSingleton<IAccessTokenSource>(provider => provider.GetRequiredService<SessionService>());
        builder.Services.AddSingleton<AccountViewModel>();
        builder.Services.AddTransient<AccountPage>();

        // Écrans du compte patient (D11) : port d'API, mémoire du bandeau « suppression annulée », attente du claim patient_id (D6).
        builder.Services.AddTransient<IPatientAccountApi, PatientAccountApi>();
        builder.Services.AddSingleton<IDeletionBannerStore, PreferencesDeletionBannerStore>();
        builder.Services.AddTransient<PatientIdClaimWaiter>();
        builder.Services.AddTransient<RegistrationGate>();
        builder.Services.AddTransient<ProfileViewModel>();
        builder.Services.AddTransient<ConsentsViewModel>();
        builder.Services.AddTransient<DependentsViewModel>();
        builder.Services.AddTransient<AccountDeletionViewModel>();
        builder.Services.AddTransient<OnboardingViewModel>();
        builder.Services.AddTransient<ProfilePage>();
        builder.Services.AddTransient<OnboardingPage>();
        builder.Services.AddTransient<DependentsPage>();
        builder.Services.AddTransient<ConsentsPage>();
        builder.Services.AddTransient<AccountDeletionPage>();

        // Annuaire (itération 14, D10 à D12) : recherche et fiches publiques, favoris, couverture CMU ; cache hors connexion, données réduites,
        // géolocalisation et actions natives. Lien des fiches partagées et tuiles de la carte : section HealthyDirectory de la configuration.
        builder.Services.AddSingleton(builder.Configuration.GetSection(DirectoryOptions.SectionName).Get<DirectoryOptions>() ?? new DirectoryOptions());
        builder.Services.AddSingleton<IKeyValueStore, PreferencesKeyValueStore>();
        builder.Services.AddSingleton<IDirectoryCache, StoredDirectoryCache>();
        builder.Services.AddSingleton<IDataSavingSettings, PreferencesDataSavingSettings>();
        builder.Services.AddSingleton<ILocationProvider, DeviceLocationProvider>();
        builder.Services.AddSingleton<INativeActions, DeviceNativeActions>();
        builder.Services.AddTransient<IDirectoryApi, DirectoryApi>();
        builder.Services.AddTransient<SearchViewModel>();
        builder.Services.AddTransient<ProfessionalViewModel>();
        // Créneaux de la fiche (itération 15, D10) : lecture anonyme, aucune réservation, jamais de cache.
        builder.Services.AddTransient<IAvailabilityApi, AvailabilityApi>();
        builder.Services.AddTransient<SlotPickerViewModel>();
        builder.Services.AddTransient<EstablishmentViewModel>();
        builder.Services.AddTransient<FavoritesViewModel>();
        builder.Services.AddTransient<CoverageViewModel>();
        builder.Services.AddTransient<SearchPage>();
        builder.Services.AddTransient<ProfessionalPage>();
        builder.Services.AddTransient<EstablishmentPage>();
        builder.Services.AddTransient<FavoritesPage>();
        builder.Services.AddTransient<CoveragePage>();

        // Client d'API et sonde de la Gateway sur IHttpClientFactory (REV-10-013, D14).
        builder.Services.AddHealthyApiClient();

        return builder.Build();
    }
}
