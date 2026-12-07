using System.Net.Http.Headers;

namespace Healthy.Mobile.Core.Authentication;

/// <summary>Ajoute <c>Authorization: Bearer</c> à chaque requête sortante lorsqu'un jeton d'accès est disponible.</summary>
public sealed class BearerTokenHandler : DelegatingHandler
{
    private readonly IAccessTokenSource _source;

    /// <summary>Crée le gestionnaire sur la source du jeton.</summary>
    public BearerTokenHandler(IAccessTokenSource source)
    {
        _source = source;
    }

    /// <inheritdoc />
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = _source.AccessToken;
        if (!string.IsNullOrEmpty(token) && request.Headers.Authorization is null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
