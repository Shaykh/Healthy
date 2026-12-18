using System.Collections.Concurrent;
using System.Net;

namespace Healthy.Shared.Testing.Web;

/// <summary>
/// Gestionnaire HTTP de test qui garde les cookies de Keycloak par nom, sans tenir compte de l'attribut <c>Secure</c> ni du chemin. Keycloak 26 pose
/// <c>Secure; SameSite=None</c> sur les hôtes de boucle locale (<c>localhost</c>), même en HTTP : un navigateur les accepte pour <c>localhost</c>, mais
/// <see cref="CookieContainer"/> ne renvoie jamais un cookie <c>Secure</c> sur <c>http://</c>. Un seul realm par navigateur de test.
/// </summary>
public sealed class LoopbackCookieHandler : DelegatingHandler
{
    private readonly ConcurrentDictionary<string, string> _cookies = new();

    /// <summary>Crée le gestionnaire (sans redirection automatique : les tests suivent les redirections à la main).</summary>
    public LoopbackCookieHandler()
        : base(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
    }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (!_cookies.IsEmpty)
            request.Headers.TryAddWithoutValidation("Cookie", string.Join("; ", _cookies.Select(c => $"{c.Key}={c.Value}")));

        var response = await base.SendAsync(request, cancellationToken);
        if (response.Headers.TryGetValues("Set-Cookie", out var values))
        {
            foreach (var raw in values)
            {
                var pair = raw.Split(';', 2)[0];
                var separator = pair.IndexOf('=', StringComparison.Ordinal);
                if (separator < 0)
                    continue;

                var name = pair[..separator].Trim();
                var value = pair[(separator + 1)..].Trim();
                if (value.Length == 0 || raw.Contains("max-age=0", StringComparison.OrdinalIgnoreCase) || raw.Contains("1970", StringComparison.Ordinal))
                    _cookies.TryRemove(name, out _);
                else
                    _cookies[name] = value;
            }
        }

        return response;
    }
}
