using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.ViewModels;
using Healthy.Mobile.Patient.Authentication;
using Healthy.Mobile.Patient.Pages;
using Healthy.Mobile.Patient.Resources.Strings;
using Healthy.Mobile.Patient.Storage;
using Healthy.Mobile.UI.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Mobile.Patient;

/// <summary>Point d'entrée MAUI de l'application Patient.</summary>
public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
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

        // Client d'API et sonde de la Gateway sur IHttpClientFactory (REV-10-013, D14).
        builder.Services.AddHealthyApiClient();

        return builder.Build();
    }
}
