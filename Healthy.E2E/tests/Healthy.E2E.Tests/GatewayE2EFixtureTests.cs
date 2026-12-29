using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests;

/// <summary>Jeton par défaut de la fixture sur une exécution plus longue que sa durée de vie : Keycloak et Gateway simulés, sans pile.</summary>
public sealed class GatewayE2EFixtureTests : IDisposable
{
    private readonly HttpListener _server = new();
    private readonly string _baseUrl;
    private readonly List<string> _issued = [];
    private readonly List<string?> _received = [];

    public GatewayE2EFixtureTests()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        _baseUrl = $"http://localhost:{((IPEndPoint)probe.LocalEndpoint).Port}";
        probe.Stop();

        _server.Prefixes.Add($"{_baseUrl}/");
        _server.Start();
        _ = ServeAsync();
    }

    [Fact]
    public async Task Given_ADefaultTokenAboutToExpire_When_SendingARequest_Then_AFreshTokenIsSent()
    {
        using var fixture = await CreateFixtureAsync();

        await fixture.GetAsync("/api/invoices");

        _issued.Count.ShouldBe(2);
        _received.ShouldBe([$"Bearer {_issued[1]}"]);
    }

    [Fact]
    public async Task Given_AnExplicitToken_When_SendingARequest_Then_ItIsSentAsIs()
    {
        using var fixture = await CreateFixtureAsync();

        await fixture.SendAsync(HttpMethod.Get, "/api/invoices", bearerToken: _issued[0]);

        _issued.Count.ShouldBe(1);
        _received.ShouldBe([$"Bearer {_issued[0]}"]);
    }

    public void Dispose() => _server.Close();

    private async Task<GatewayE2EFixture> CreateFixtureAsync()
    {
        var settings = new Dictionary<string, string>
        {
            ["GatewayBaseUrl"] = _baseUrl,
            ["AuthMode"] = nameof(E2EAuthMode.Keycloak),
            ["BearerToken"] = string.Empty,
            ["KeycloakTokenUrl"] = $"{_baseUrl}/token"
        };
        var fixture = new GatewayE2EFixture(settings.GetValueOrDefault);
        await fixture.InitializeAsync();
        return fixture;
    }

    /// <summary>Émet sur <c>/token</c> des jetons de 30 s, sous la marge de renouvellement ; ailleurs, note l'en-tête reçu.</summary>
    private async Task ServeAsync()
    {
        while (_server.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await _server.GetContextAsync();
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
            {
                return;
            }

            var body = "{}";
            if (context.Request.Url!.AbsolutePath == "/token")
            {
                var payload = JsonSerializer.Serialize(new { iat = 1000, exp = 1030, jti = _issued.Count });
                _issued.Add($"e30.{Convert.ToBase64String(Encoding.UTF8.GetBytes(payload)).TrimEnd('=').Replace('+', '-').Replace('/', '_')}.signature");
                body = JsonSerializer.Serialize(new { access_token = _issued[^1] });
            }
            else
            {
                _received.Add(context.Request.Headers["Authorization"]);
            }

            context.Response.ContentType = "application/json";
            context.Response.Close(Encoding.UTF8.GetBytes(body), willBlock: false);
        }
    }
}
