namespace Healthy.Mobile.Core.Api;

/// <summary>
/// Ajoute l'en-tête de corrélation à chaque requête sortante (même nom que les clients web, voir <c>Healthy.Web/projects/shared/http</c>).
/// L'identifiant est stable pour la durée de vie du gestionnaire (une session de l'application) ; un en-tête déjà posé par l'appelant est conservé.
/// </summary>
public sealed class CorrelationIdHandler : DelegatingHandler
{
    /// <summary>Nom de l'en-tête de corrélation.</summary>
    public const string HeaderName = "X-Correlation-ID";

    private readonly string _correlationId;

    /// <summary>Crée le gestionnaire ; sans identifiant fourni, un GUID est généré une fois.</summary>
    public CorrelationIdHandler(string? correlationId = null)
    {
        _correlationId = string.IsNullOrWhiteSpace(correlationId) ? Guid.NewGuid().ToString() : correlationId;
    }

    /// <inheritdoc />
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (!request.Headers.Contains(HeaderName))
        {
            request.Headers.Add(HeaderName, _correlationId);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
