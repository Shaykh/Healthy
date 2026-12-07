using Healthy.Mobile.Core.Api.Generated;
using Microsoft.Kiota.Abstractions.Authentication;
using Microsoft.Kiota.Http.HttpClientLibrary;

namespace Healthy.Mobile.Core.Api;

/// <summary>Construit le client d'API généré (Kiota) sur un <see cref="HttpClient"/> fourni par <see cref="IHttpClientFactory"/> (REV-10-013, D14).</summary>
public static class HealthyApiClientFactory
{
    /// <summary>Nom du client HTTP nommé de la Gateway (gestionnaires de corrélation et d'authentification, URL de base).</summary>
    public const string HttpClientName = "healthy-gateway";

    /// <summary>
    /// Crée un client d'API sur un <see cref="HttpClient"/> déjà configuré (gestionnaires et authentification posés par la fabrique de clients HTTP) :
    /// le client Kiota ne crée ni <see cref="HttpClient"/> ni gestionnaire, il ne possède donc aucune connexion.
    /// </summary>
    /// <param name="httpClient">Client HTTP de la fabrique (<see cref="HttpClientName"/>).</param>
    /// <param name="options">URL de la Gateway.</param>
    public static HealthyApiClient Create(HttpClient httpClient, HealthyApiOptions options)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(options);
        RequireBaseUrl(options);

        var adapter = new HttpClientRequestAdapter(new AnonymousAuthenticationProvider(), httpClient: httpClient)
        {
            BaseUrl = options.BaseUrl.TrimEnd('/'),
        };
        return new HealthyApiClient(adapter);
    }

    /// <summary>
    /// Crée un client sans fabrique de clients HTTP : réservé aux tests, qui injectent le gestionnaire terminal.
    /// L'application passe par <see cref="Create(HttpClient, HealthyApiOptions)"/> et <c>AddHealthyApiClient</c>.
    /// </summary>
    internal static HealthyApiClient Create(HealthyApiOptions options, HttpMessageHandler? innerHandler = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        RequireBaseUrl(options);

        var handler = new CorrelationIdHandler { InnerHandler = innerHandler ?? new HttpClientHandler() };
        return Create(new HttpClient(handler), options);
    }

    private static void RequireBaseUrl(HealthyApiOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.BaseUrl))
        {
            throw new ArgumentException("The gateway base URL must not be empty.", nameof(options));
        }
    }
}
