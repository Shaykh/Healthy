namespace Healthy.Mobile.Core.Api;

/// <summary>Sonde de la Gateway (<c>GET /health</c>) : premier appel réel de l'application (CT-11-016).</summary>
public interface IGatewayHealthChecker
{
    /// <summary>Vrai si la Gateway répond par un statut de succès ; faux sur tout autre statut ou toute erreur réseau (jamais d'exception).</summary>
    Task<bool> CheckAsync(CancellationToken cancellationToken = default);
}

/// <summary>Implémentation sur le <see cref="HttpClient"/> nommé de la fabrique (<see cref="HealthyApiClientFactory.HttpClientName"/>).</summary>
public sealed class GatewayHealthChecker : IGatewayHealthChecker
{
    private readonly IHttpClientFactory _factory;

    /// <summary>Crée la sonde sur la fabrique de clients HTTP.</summary>
    public GatewayHealthChecker(IHttpClientFactory factory)
    {
        _factory = factory;
    }

    /// <inheritdoc />
    public async Task<bool> CheckAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var client = _factory.CreateClient(HealthyApiClientFactory.HttpClientName);
            using var response = await client.GetAsync("health", cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }
}
