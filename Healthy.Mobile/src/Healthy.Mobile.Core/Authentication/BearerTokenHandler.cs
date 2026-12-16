using System.Net;
using System.Net.Http.Headers;

namespace Healthy.Mobile.Core.Authentication;

/// <summary>
/// Ajoute <c>Authorization: Bearer</c> à chaque requête sortante lorsqu'un jeton d'accès est disponible (REV-11-008). Le jeton est rafraîchi
/// <b>avant</b> son expiration (marge de <see cref="ExpiryMargin"/>) ou, sur un <c>401</c>, <b>une seule fois</b> par requête : la requête est alors
/// rejouée avec le nouveau jeton, et un second <c>401</c> est rendu tel quel (aucune boucle).
/// </summary>
public sealed class BearerTokenHandler : DelegatingHandler
{
    /// <summary>Marge avant l'expiration à partir de laquelle le jeton est rafraîchi d'avance.</summary>
    public static readonly TimeSpan ExpiryMargin = TimeSpan.FromSeconds(30);

    private readonly IAccessTokenSource _source;
    private readonly TimeProvider _clock;

    /// <summary>Crée le gestionnaire sur la source du jeton ; l'horloge est injectée pour tester l'expiration.</summary>
    public BearerTokenHandler(IAccessTokenSource source, TimeProvider? clock = null)
    {
        _source = source;
        _clock = clock ?? TimeProvider.System;
    }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = _source.AccessToken;
        if (string.IsNullOrEmpty(token) || request.Headers.Authorization is not null)
        {
            return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }

        var refreshed = false;
        if (_source.AccessTokenExpiresAt is { } expiresAt && expiresAt - ExpiryMargin <= _clock.GetUtcNow())
        {
            refreshed = true;
            if (await _source.RefreshAccessTokenAsync(token, cancellationToken).ConfigureAwait(false))
            {
                token = _source.AccessToken ?? token;
            }
        }

        if (request.Content is not null)
        {
            await request.Content.LoadIntoBufferAsync(cancellationToken).ConfigureAwait(false);
        }

        var first = await SendWithTokenAsync(request, token, cancellationToken).ConfigureAwait(false);
        if (first.StatusCode != HttpStatusCode.Unauthorized || refreshed)
        {
            return first;
        }

        if (!await _source.RefreshAccessTokenAsync(token, cancellationToken).ConfigureAwait(false) || _source.AccessToken is not { Length: > 0 } fresh)
        {
            return first;
        }

        first.Dispose();
        var retry = await CloneAsync(request, cancellationToken).ConfigureAwait(false);
        return await SendWithTokenAsync(retry, fresh, cancellationToken).ConfigureAwait(false);
    }

    private Task<HttpResponseMessage> SendWithTokenAsync(HttpRequestMessage request, string token, CancellationToken cancellationToken)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return base.SendAsync(request, cancellationToken);
    }

    private static async Task<HttpRequestMessage> CloneAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var clone = new HttpRequestMessage(request.Method, request.RequestUri) { Version = request.Version, VersionPolicy = request.VersionPolicy };
        foreach (var header in request.Headers.Where(h => !string.Equals(h.Key, "Authorization", StringComparison.OrdinalIgnoreCase)))
        {
            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        foreach (var option in (IDictionary<string, object?>)request.Options)
        {
            ((IDictionary<string, object?>)clone.Options)[option.Key] = option.Value;
        }

        if (request.Content is not null)
        {
            var bytes = await request.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            var content = new ByteArrayContent(bytes);
            foreach (var header in request.Content.Headers)
            {
                content.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }

            clone.Content = content;
        }

        return clone;
    }
}
