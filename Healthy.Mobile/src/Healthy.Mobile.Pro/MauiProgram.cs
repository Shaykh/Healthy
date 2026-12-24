using Healthy.Mobile.Core.Agenda;
using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Establishments;
using Healthy.Mobile.Core.ViewModels;
using Healthy.Mobile.Pro.Pages;
using Healthy.Mobile.Pro.Resources.Strings;
using Healthy.Mobile.Pro.Services;
using Healthy.Mobile.UI.Authentication;
using Healthy.Mobile.UI.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Healthy.Mobile.Pro;

/// <summary>Point d'entrée MAUI de l'application Pro.</summary>
public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseHealthyDesignSystem()
            .UseHealthyMobileUi(AppStrings.ResourceManager);

        // Connexion (D12) : client public healthy-pro-mobile du realm professionals, sans jeton hors ligne ; la section HealthyAuth surcharge les valeurs.
        var auth = HealthyAuthOptions.ForProfessionals();
        builder.Configuration.GetSection(HealthyAuthOptions.SectionName).Bind(auth);
        builder.Services.AddSingleton(Options.Create(auth));
        builder.Services.AddHttpClient(OidcAuthenticationService.HttpClientName);
        builder.Services.AddSingleton<ISecureTokenStore, SecureStorageTokenStore>();
        builder.Services.AddSingleton<IAuthenticationService, OidcAuthenticationService>();
        builder.Services.AddSingleton<IDeviceUnlock, BiometricDeviceUnlock>();
        // Même règle de décision que l'application Patient (SessionPolicy, Core) ; seule la durée change : 12 heures (session du realm).
        builder.Services.AddSingleton(provider =>
        {
            var session = new SessionService(
                provider.GetRequiredService<IAuthenticationService>(),
                provider.GetRequiredService<ISecureTokenStore>(),
                provider.GetRequiredService<IDeviceUnlock>(),
                maxAge: SessionPolicy.ProfessionalMaxAge);
            // Session expirée, révoquée ou fermée, ou nouvelle connexion : le dernier agenda mémorisé est effacé avec elle (REV-15-007).
            AgendaSessionCleanup.Attach(session, () => provider.GetRequiredService<IAgendaCache>());
            return session;
        });
        builder.Services.AddSingleton<IAccessTokenSource>(provider => provider.GetRequiredService<SessionService>());
        builder.Services.AddSingleton<AccountViewModel>();

        // Établissement actif (claim establishments, en-tête X-Establishment-Id) et agenda en lecture seule, cache daté.
        builder.Services.AddSingleton<IKeyValueStore, PreferencesKeyValueStore>();
        builder.Services.AddSingleton<IActiveEstablishmentStore, PreferencesActiveEstablishmentStore>();
        builder.Services.AddSingleton<IAgendaCache, StoredAgendaCache>();
        builder.Services.AddTransient<IAgendaApi, AgendaApi>();
        builder.Services.AddTransient<IDirectoryApi, DirectoryApi>();
        builder.Services.AddTransient<AgendaViewModel>();
        builder.Services.AddTransient<EstablishmentChoiceViewModel>();
        builder.Services.AddTransient<AccountPage>();
        builder.Services.AddTransient<AgendaPage>();

        // Client d'API et sonde de la Gateway sur IHttpClientFactory (REV-10-013, D14) ; l'en-tête d'établissement suit le jeton.
        builder.Services.AddHealthyApiClient();
        builder.Services.AddActiveEstablishment();

        return builder.Build();
    }
}
