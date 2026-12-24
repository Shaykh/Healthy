using System.Net;
using Healthy.E2E.Tests.Seed;
using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests;

/// <summary>
/// Itération 16, correctif « second facteur » (chaîne Staff puis Keycloak) : un compte connecté par mot de passe seul qui devient administrateur d'établissement
/// (il crée un établissement) voit ses sessions ouvertes fermées par Staff : son jeton de rafraîchissement d'avant est refusé. Exige le mode Keycloak.
/// </summary>
[Collection(E2ECollection.Name)]
public sealed class SecondFactorSessionE2ETests
{
    private readonly GatewayE2EFixture _fixture;
    private readonly ProfessionalPublisher _publisher;

    public SecondFactorSessionE2ETests(GatewayE2EFixture fixture)
    {
        _fixture = fixture;
        _publisher = new ProfessionalPublisher(fixture);
    }

    [Fact]
    public async Task Given_APasswordOnlySession_When_TheAccountBecomesEstablishmentAdministrator_Then_ItsRefreshTokenIsRefused()
    {
        if (_fixture.AuthMode != E2EAuthMode.Keycloak)
            throw new InvalidOperationException("The second factor journey requires E2E:AuthMode=Keycloak.");

        var (email, lastName, _, token) = await _publisher.CreateVerifiedProfessionalAsync();

        // Session d'avant l'attribution du rôle, avec la preuve qu'elle se renouvelle : le refus qui suit ne vient pas d'un jeton inutilisable.
        var refreshToken = await SignInAsync(email);
        var (before, renewed) = await RefreshAsync(refreshToken);
        before.ShouldBe(HttpStatusCode.OK);
        refreshToken = renewed!;

        var establishment = await _publisher.SendAsync(token, HttpMethod.Post, "/api/v1/establishments",
            new { name = $"Cabinet {lastName}", kind = "practice", legalId = "CI-E2E-" + Guid.NewGuid().ToString("N")[..8], phone = "+2250700000000" }, idempotent: true);
        establishment.StatusCode.ShouldBe(HttpStatusCode.Created, await establishment.Content.ReadAsStringAsync());

        // La synchronisation de Staff est asynchrone ; la session reste valable tant qu'elle n'est pas passée (sondage borné, sans pause fixe).
        await SeedWait.UntilAsync(
            "the refresh token opened before the administrator role is refused",
            async () =>
            {
                var (status, next) = await RefreshAsync(refreshToken);
                refreshToken = next ?? refreshToken;
                return status;
            },
            status => status == HttpStatusCode.BadRequest,
            status => $"refresh answered {(int)status}");
    }

    private string TokenUrl => $"{_fixture.KeycloakBaseUrl}/realms/professionals/protocol/openid-connect/token";

    private async Task<string> SignInAsync(string email)
    {
        var (status, refreshToken) = await TokenAsync(new() { ["grant_type"] = "password", ["username"] = email, ["password"] = ProfessionalPublisher.Password });
        status.ShouldBe(HttpStatusCode.OK);
        return refreshToken!;
    }

    private Task<(HttpStatusCode Status, string? RefreshToken)> RefreshAsync(string refreshToken) =>
        TokenAsync(new() { ["grant_type"] = "refresh_token", ["refresh_token"] = refreshToken });

    private async Task<(HttpStatusCode Status, string? RefreshToken)> TokenAsync(Dictionary<string, string> fields)
    {
        // Client healthy-e2e : seul client de développement autorisé au flux par mot de passe.
        fields["client_id"] = "healthy-e2e";
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        using var form = new FormUrlEncodedContent(fields);
        using var response = await client.PostAsync(TokenUrl, form);
        if (response.StatusCode != HttpStatusCode.OK)
            return (response.StatusCode, null);
        return (response.StatusCode, (await ProfessionalPublisher.ReadAsync(response)).GetProperty("refresh_token").GetString());
    }
}
