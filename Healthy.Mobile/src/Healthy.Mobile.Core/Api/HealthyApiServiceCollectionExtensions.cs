using Healthy.Mobile.Core.Api.Generated;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Establishments;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Healthy.Mobile.Core.Api;

/// <summary>Enregistrement du client d'API sur <see cref="IHttpClientFactory"/> (REV-10-013, D14).</summary>
public static class HealthyApiServiceCollectionExtensions
{
    /// <summary>
    /// Déclare le client HTTP nommé <see cref="HealthyApiClientFactory.HttpClientName"/> (URL de <see cref="HealthyApiOptions"/>, en-tête de corrélation stable
    /// pour la session de l'application, jeton d'accès de <see cref="IAccessTokenSource"/>), le client d'API généré et la sonde de santé.
    /// Exige <see cref="IAccessTokenSource"/> et <see cref="HealthyApiOptions"/> (via <c>IOptions</c>) dans le conteneur.
    /// </summary>
    public static IServiceCollection AddHealthyApiClient(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        var sessionCorrelationId = Guid.NewGuid().ToString();
        services.AddTransient(_ => new CorrelationIdHandler(sessionCorrelationId));
        services.AddTransient<BearerTokenHandler>();
        services
            .AddHttpClient(HealthyApiClientFactory.HttpClientName, (provider, client) =>
            {
                var options = provider.GetRequiredService<IOptions<HealthyApiOptions>>().Value;
                client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
            })
            .AddHttpMessageHandler<CorrelationIdHandler>()
            .AddHttpMessageHandler<BearerTokenHandler>();
        services.AddTransient(provider => HealthyApiClientFactory.Create(
            provider.GetRequiredService<IHttpClientFactory>().CreateClient(HealthyApiClientFactory.HttpClientName),
            provider.GetRequiredService<IOptions<HealthyApiOptions>>().Value));
        services.AddTransient<IGatewayHealthChecker, GatewayHealthChecker>();
        return services;
    }

    /// <summary>
    /// Seneya Pro : déclare l'établissement actif (<see cref="IActiveEstablishment"/>, exige <see cref="IActiveEstablishmentStore"/> et <see cref="IAccessTokenSource"/>)
    /// et ajoute à la suite des gestionnaires du client d'API celui qui pose <c>X-Establishment-Id</c> sur chaque appel (D12). À appeler avec
    /// <see cref="AddHealthyApiClient"/>.
    /// </summary>
    public static IServiceCollection AddActiveEstablishment(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<IActiveEstablishment, ActiveEstablishmentService>();
        services.AddTransient<ActiveEstablishmentHandler>();
        services.AddHttpClient(HealthyApiClientFactory.HttpClientName).AddHttpMessageHandler<ActiveEstablishmentHandler>();
        return services;
    }
}
