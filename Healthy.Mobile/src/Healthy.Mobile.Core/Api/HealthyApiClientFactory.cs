using Healthy.Mobile.Core.Api.Generated;
using Microsoft.Kiota.Abstractions.Authentication;
using Microsoft.Kiota.Http.HttpClientLibrary;

namespace Healthy.Mobile.Core.Api;

/// <summary>Construit le client d'API généré (Kiota) : URL de la Gateway par configuration, en-tête de corrélation sur chaque requête.</summary>
public static class HealthyApiClientFactory
{
    /// <summary>Crée un client sans authentification (aucune connexion avant l'itération 11).</summary>
    /// <param name="options">URL de la Gateway.</param>
    /// <param name="innerHandler">Gestionnaire HTTP terminal ; <see cref="HttpClientHandler"/> par défaut (remplacé dans les tests).</param>
    public static HealthyApiClient Create(HealthyApiOptions options, HttpMessageHandler? innerHandler = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrWhiteSpace(options.BaseUrl))
        {
            throw new ArgumentException("The gateway base URL must not be empty.", nameof(options));
        }

        var handler = new CorrelationIdHandler { InnerHandler = innerHandler ?? new HttpClientHandler() };
        var adapter = new HttpClientRequestAdapter(new AnonymousAuthenticationProvider(), httpClient: new HttpClient(handler))
        {
            BaseUrl = options.BaseUrl.TrimEnd('/'),
        };
        return new HealthyApiClient(adapter);
    }
}
