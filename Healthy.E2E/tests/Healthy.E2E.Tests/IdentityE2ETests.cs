using System.Net;
using System.Text.Json;
using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests;

/// <summary>
/// Identité de l'itération 11 contre la pile complète (CT-11-007, CT-11-010, CT-11-014) : jetons réels des deux realms
/// (<c>professionals</c> par mot de passe, <c>patients</c> par le flux de code SMS et le simulateur). Ces cas exigent le mode Keycloak.
/// </summary>
[Collection(E2ECollection.Name)]
public sealed class IdentityE2ETests
{
    private const string EstablishmentHeader = "X-Establishment-Id";
    private const string MemberEstablishment = "11111111-1111-4111-8111-111111111111";
    private const string OtherEstablishment = "99999999-9999-4999-8999-999999999999";

    private readonly GatewayE2EFixture _fixture;

    public IdentityE2ETests(GatewayE2EFixture fixture) => _fixture = fixture;

    private static void RequireKeycloakMode(GatewayE2EFixture fixture)
    {
        if (fixture.AuthMode != E2EAuthMode.Keycloak)
            throw new InvalidOperationException("The identity E2E tests require E2E:AuthMode=Keycloak.");
    }

    private async Task<HttpResponseMessage> GetWithEstablishmentAsync(string token, string establishmentId)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/patients");
        request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {token}");
        request.Headers.TryAddWithoutValidation(EstablishmentHeader, establishmentId);
        return await _fixture.HttpClient.SendAsync(request);
    }

    private static async Task<string?> ProblemCodeAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        if (string.IsNullOrWhiteSpace(content))
            return null;
        try
        {
            using var doc = JsonDocument.Parse(content);
            return doc.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    [Fact]
    public async Task Gateway_EstablishmentOutsideTheTokenClaim_Returns403NotMember_WithARealProfessionalsToken()
    {
        RequireKeycloakMode(_fixture);
        var token = await _fixture.RequestProfessionalTokenAsync("pro-multi", "pro-dev-password");

        var response = await GetWithEstablishmentAsync(token, OtherEstablishment);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (response.Content.Headers.ContentType?.MediaType ?? "").ShouldContain("json");
        (await ProblemCodeAsync(response)).ShouldBe("establishment.not_member");
    }

    [Fact]
    public async Task Gateway_EstablishmentOfTheTokenClaim_IsNotRefusedAsNotMember_WithARealProfessionalsToken()
    {
        RequireKeycloakMode(_fixture);
        var token = await _fixture.RequestProfessionalTokenAsync("pro-multi", "pro-dev-password");

        var response = await GetWithEstablishmentAsync(token, MemberEstablishment);

        response.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);
        response.StatusCode.ShouldNotBe(HttpStatusCode.BadRequest);
        (await ProblemCodeAsync(response)).ShouldNotBe("establishment.not_member");
    }

    [Fact]
    public async Task Gateway_PatientsRealmToken_ObtainedByTheSmsCodeFlow_IsAcceptedByTheGateway()
    {
        RequireKeycloakMode(_fixture);
        var phone = PatientOtpLogin.NewPhoneNumber();

        var token = await PatientOtpLogin.SignInAsync(_fixture.KeycloakBaseUrl, phone);

        // Jeton valide du realm `patients` : la Gateway et le service l'acceptent (pas de 401) ; la route héritée exige un rôle de
        // personnel, donc le patient reçoit 403 (authentifié mais non autorisé).
        var response = await _fixture.SendAsync(HttpMethod.Get, "/api/patients", bearerToken: token);
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var tamperedResponse = await _fixture.SendAsync(HttpMethod.Get, "/api/patients", bearerToken: token + "x");
        tamperedResponse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
