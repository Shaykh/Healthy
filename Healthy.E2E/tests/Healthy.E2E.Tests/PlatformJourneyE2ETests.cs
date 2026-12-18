using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests;

/// <summary>
/// CT-12-022 et CT-14-019 : parcours 3.2 du chapeau des spécifications (« le Dr Kouassi rejoint la plateforme ») de bout en bout sur la pile complète, jusqu'à l'état
/// « publié » : compte créé dans Keycloak, profil, justificatifs, vérification par la vérificatrice, établissement, site, acte, vérification de
/// l'établissement ; les claims <c>professional_id</c> et <c>establishments</c> sont rafraîchis par la synchronisation de Staff (D7) et les e-mails sont
/// lus par l'API de Mailpit (D8). Exige le mode Keycloak.
/// </summary>
[Collection(E2ECollection.Name)]
public sealed class PlatformJourneyE2ETests
{
    private const string EstablishmentHeader = "X-Establishment-Id";
    private const string Password = "e2e-pro-password-1";

    private static readonly byte[] Pdf = "%PDF-1.7\n1 0 obj\n<<>>\nendobj\n"u8.ToArray();
    private static readonly TimeSpan EventualTimeout = TimeSpan.FromSeconds(60);

    private readonly GatewayE2EFixture _fixture;

    public PlatformJourneyE2ETests(GatewayE2EFixture fixture) => _fixture = fixture;

    private static string Setting(string name, string defaultValue) =>
        Environment.GetEnvironmentVariable($"E2E__{name}") ?? defaultValue;

    private static string KeycloakBase => Setting("KeycloakBaseUrl", "http://localhost:8080").TrimEnd('/');

    private static string MailpitBase => Setting("MailpitBaseUrl", "http://localhost:8025").TrimEnd('/');

    [Fact]
    public async Task Given_NewProfessional_When_RunningJourney32_Then_TheEstablishmentIsPublished()
    {
        if (_fixture.AuthMode != E2EAuthMode.Keycloak)
            throw new InvalidOperationException("The platform journey requires E2E:AuthMode=Keycloak.");

        var email = $"dr.kouassi.{Guid.NewGuid():N}@e2e.seneya.local";

        // 1. Inscription : le compte est créé dans le realm professionals (l'écran d'inscription du navigateur n'est pas rejouable en HTTP).
        await CreateKeycloakUserAsync(email);
        var token = await _fixture.RequestProfessionalTokenAsync(email, Password);

        // 2. Profil : création au premier appel ; la synchronisation de Staff pose professional_id, visible au jeton suivant.
        var profile = await SendAsync(token, HttpMethod.Put, "/api/v1/professionals/me", new
        {
            firstName = "Kouassi",
            lastName = "Konan",
            profession = "medecin",
            specialtyCodes = new[] { "medecine-generale" },
            orderNumber = "CI-E2E-" + Guid.NewGuid().ToString("N")[..6]
        });
        profile.StatusCode.ShouldBe(HttpStatusCode.OK, await profile.Content.ReadAsStringAsync());
        var professionalId = (await ReadAsync(profile)).GetProperty("id").GetGuid();
        token = await RefreshUntilAsync(email, claims => claims.TryGetProperty("professional_id", out var id) && id.GetString() == professionalId.ToString(), "professional_id");

        // 3. Soumission sans justificatif : la pièce manquante est nommée ; puis les trois pièces sont déposées (Gateway vers Compliance, stockage objet).
        var incomplete = await SendAsync(token, HttpMethod.Post, "/api/v1/professionals/me/submit");
        incomplete.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await incomplete.Content.ReadAsStringAsync()).ShouldContain("staff.missing_document");
        foreach (var kind in new[] { "diploma", "identity", "order_registration" })
            (await UploadAsync(token, null, kind, professionalId)).StatusCode.ShouldBe(HttpStatusCode.Created);

        // 4. Soumission : Staff apprend les justificatifs par l'événement de Compliance (asynchrone) ; la soumission est rejouée jusqu'à son acceptation.
        await EventuallyAsync("professional submission", async () =>
        {
            var submitted = await SendAsync(token, HttpMethod.Post, "/api/v1/professionals/me/submit");
            return submitted.StatusCode == HttpStatusCode.OK;
        });

        // 5. Vérificatrice : le dossier est dans la file, les justificatifs s'ouvrent par un lien signé, puis le profil est validé.
        var verifier = await _fixture.RequestProfessionalTokenAsync("platform-verifier", "pro-dev-password");
        await EventuallyAsync("professional in the verification queue", async () =>
        {
            var queue = await ReadAsync(await SendAsync(verifier, HttpMethod.Get, "/api/v1/verifications/professionals"));
            return queue.GetProperty("items").EnumerateArray().Any(item => item.GetProperty("subjectId").GetGuid() == professionalId);
        });
        var documents = await ReadAsync(await SendAsync(verifier, HttpMethod.Get, $"/api/v1/documents?subjectId={professionalId}"));
        var firstDocument = documents.EnumerateArray().First().GetProperty("id").GetGuid();
        var link = await SendAsync(verifier, HttpMethod.Get, $"/api/v1/documents/{firstDocument}");
        link.StatusCode.ShouldBe(HttpStatusCode.OK, await link.Content.ReadAsStringAsync());
        (await SendAsync(verifier, HttpMethod.Post, $"/api/v1/professionals/{professionalId}/verify")).StatusCode.ShouldBe(HttpStatusCode.OK);

        // 6. L'e-mail « profil vérifié » arrive dans Mailpit (le seul que reçoit ce professionnel jusqu'ici).
        await EventuallyAsync("professional e-mail in Mailpit", async () => await CountMailsAsync(email) >= 1);

        // 7. Établissement : cabinet créé (Idempotency-Key), le claim establishments le reflète après rafraîchissement.
        var created = await SendAsync(token, HttpMethod.Post, "/api/v1/establishments", new { name = "Cabinet du Dr Kouassi", kind = "practice", legalId = "CI-E2E-001", phone = "+2250700000000" }, idempotent: true);
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var establishmentId = (await ReadAsync(created)).GetProperty("id").GetGuid();
        token = await RefreshUntilAsync(email, claims => HasAdminRole(claims, establishmentId), "establishments");
        (await ReadAsync(await SendAsync(token, HttpMethod.Get, "/api/v1/establishments/mine"))).EnumerateArray()
            .Select(e => e.GetProperty("id").GetGuid()).ShouldContain(establishmentId);

        // 8. Soumission sans site refusée ; site avec commune et point de repère ; autorisation déposée ; soumission acceptée (projection asynchrone).
        var noSite = await SendAsync(token, HttpMethod.Post, $"/api/v1/establishments/{establishmentId}/submit", establishment: establishmentId);
        noSite.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await noSite.Content.ReadAsStringAsync()).ShouldContain("directory.missing_site");
        var site = await SendAsync(token, HttpMethod.Post, $"/api/v1/establishments/{establishmentId}/sites",
            new { name = "Site principal", communeCode = "cocody", landmark = "Face a la pharmacie", openingHours = new { monday = new[] { "08:00-17:00" } } },
            idempotent: true, establishment: establishmentId);
        site.StatusCode.ShouldBe(HttpStatusCode.Created, await site.Content.ReadAsStringAsync());
        (await UploadAsync(token, establishmentId, "establishment_authorisation", establishmentId)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await EventuallyAsync("establishment submission", async () =>
        {
            var submitted = await SendAsync(token, HttpMethod.Post, $"/api/v1/establishments/{establishmentId}/submit", establishment: establishmentId);
            return submitted.StatusCode == HttpStatusCode.OK;
        });

        // 9. Acte : 30 minutes, 15 000 XOF (RG-018), pour l'agenda du professionnel.
        var act = await SendAsync(token, HttpMethod.Post, "/api/v1/acts",
            new { professionalId, label = "Consultation", durationMinutes = 30, feeXof = 15000, depositXof = 0, cmuCovered = false, onlineBooking = true },
            idempotent: true, establishment: establishmentId);
        act.StatusCode.ShouldBe(HttpStatusCode.Created, await act.Content.ReadAsStringAsync());

        // 10. Vérificatrice : dossier de l'établissement dans la file, validation.
        await EventuallyAsync("establishment in the verification queue", async () =>
        {
            var queue = await ReadAsync(await SendAsync(verifier, HttpMethod.Get, "/api/v1/verifications/establishments"));
            return queue.GetProperty("items").EnumerateArray().Any(item => item.GetProperty("subjectId").GetGuid() == establishmentId);
        });
        var verified = await SendAsync(verifier, HttpMethod.Post, $"/api/v1/establishments/{establishmentId}/verify");
        verified.StatusCode.ShouldBe(HttpStatusCode.OK, await verified.Content.ReadAsStringAsync());

        // 11. Publié : l'établissement compte un praticien vérifié membre actif (RG-013) ; l'administrateur reçoit l'e-mail de validation.
        await EventuallyAsync("published establishment", async () =>
        {
            var current = await ReadAsync(await SendAsync(token, HttpMethod.Get, $"/api/v1/establishments/{establishmentId}", establishment: establishmentId));
            return current.GetProperty("status").GetString() == "published";
        });
        await EventuallyAsync("establishment e-mail in Mailpit", async () => await CountMailsAsync(email) >= 2);

        // 12. Annuaire public (itération 14, CT-14-019) : sans jeton, la projection (asynchrone) expose le praticien et l'établissement publiés.
        await EventuallyAsync("professional in the anonymous search", async () =>
        {
            var search = await _fixture.SendAsync(HttpMethod.Get, "/api/v1/directory/search?q=Kouassi&commune=cocody", authenticated: false);
            search.StatusCode.ShouldBe(HttpStatusCode.OK, await search.Content.ReadAsStringAsync());
            return (await ReadAsync(search)).GetProperty("items").EnumerateArray().Any(item => item.GetProperty("id").GetGuid() == professionalId);
        });
        var professionalProfile = await _fixture.SendAsync(HttpMethod.Get, $"/api/v1/directory/professionals/{professionalId}", authenticated: false);
        professionalProfile.StatusCode.ShouldBe(HttpStatusCode.OK, await professionalProfile.Content.ReadAsStringAsync());
        var professionalJson = await ReadAsync(professionalProfile);
        professionalJson.GetProperty("verified").GetBoolean().ShouldBeTrue();
        professionalJson.GetProperty("acts").EnumerateArray().Any(a => a.GetProperty("feeXof").GetInt32() == 15000).ShouldBeTrue();
        professionalJson.GetProperty("practiceSites").GetArrayLength().ShouldBeGreaterThan(0);

        var establishmentProfile = await _fixture.SendAsync(HttpMethod.Get, $"/api/v1/directory/establishments/{establishmentId}", authenticated: false);
        establishmentProfile.StatusCode.ShouldBe(HttpStatusCode.OK, await establishmentProfile.Content.ReadAsStringAsync());
        var establishmentJson = await ReadAsync(establishmentProfile);
        establishmentJson.GetProperty("sites").GetArrayLength().ShouldBeGreaterThan(0);
        establishmentJson.GetProperty("practitioners").EnumerateArray().Any(p => p.GetProperty("id").GetGuid() == professionalId).ShouldBeTrue();

        // Une fiche inconnue (ou non publiée) est introuvable pour tous.
        foreach (var kind in new[] { "professionals", "establishments" })
        {
            var missing = await _fixture.SendAsync(HttpMethod.Get, $"/api/v1/directory/{kind}/{Guid.NewGuid()}", authenticated: false);
            missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await missing.Content.ReadAsStringAsync()).ShouldContain("directory.not_found");
        }

        // 13. Favori (itération 14, REV-14-004, CT-14-019) : un patient connecté par OTP met le praticien publié en favori (la fiche « disponible » de Patient vient de
        // directory.listing-changed par RabbitMQ), puis la suspension du praticien par platform-admin le rend indisponible.
        var patientPhone = PatientOtpLogin.NewPhoneNumber();
        var patientToken = await PatientOtpLogin.SignInAsync(_fixture.KeycloakBaseUrl, patientPhone);
        var patientProfile = await SendAsync(patientToken, HttpMethod.Put, "/api/v1/patients/me", new { firstName = "Awa", lastName = "Kone", dateOfBirth = "1990-05-12", gender = "female" });
        patientProfile.StatusCode.ShouldBe(HttpStatusCode.OK, await patientProfile.Content.ReadAsStringAsync());

        Guid favoriteId = Guid.Empty;
        await EventuallyAsync("favorite added once the listing reached Patient", async () =>
        {
            var added = await SendAsync(patientToken, HttpMethod.Post, "/api/v1/patients/me/favorites", new { targetId = professionalId, targetKind = "professional" }, idempotent: true);
            if (added.StatusCode == HttpStatusCode.NotFound)
                return false; // directory.not_found : la projection directory_listings de Patient n'a pas encore reçu la fiche.
            added.StatusCode.ShouldBe(HttpStatusCode.Created, await added.Content.ReadAsStringAsync());
            favoriteId = (await ReadAsync(added)).GetProperty("id").GetGuid();
            return true;
        });
        var duplicate = await SendAsync(patientToken, HttpMethod.Post, "/api/v1/patients/me/favorites", new { targetId = professionalId, targetKind = "professional" }, idempotent: true);
        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await duplicate.Content.ReadAsStringAsync()).ShouldContain("patient.favorite_already_exists");
        var favorite = (await ReadAsync(await SendAsync(patientToken, HttpMethod.Get, "/api/v1/patients/me/favorites"))).EnumerateArray().Single(f => f.GetProperty("id").GetGuid() == favoriteId);
        favorite.GetProperty("available").GetBoolean().ShouldBeTrue();
        favorite.GetProperty("targetId").GetGuid().ShouldBe(professionalId);

        var platformAdmin = await _fixture.RequestProfessionalTokenAsync("platform-admin", "pro-dev-password");
        var suspended = await SendAsync(platformAdmin, HttpMethod.Post, $"/api/v1/professionals/{professionalId}/suspend", new { reason = "E2E review", cancelUpcomingAppointments = false });
        suspended.StatusCode.ShouldBe(HttpStatusCode.OK, await suspended.Content.ReadAsStringAsync());

        await EventuallyAsync("favorite unavailable after the suspension", async () =>
        {
            var current = (await ReadAsync(await SendAsync(patientToken, HttpMethod.Get, "/api/v1/patients/me/favorites"))).EnumerateArray().Single(f => f.GetProperty("id").GetGuid() == favoriteId);
            return !current.GetProperty("available").GetBoolean();
        });
        (await _fixture.SendAsync(HttpMethod.Get, $"/api/v1/directory/professionals/{professionalId}", authenticated: false)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Given_PlatformRoutes_When_CalledWithoutToken_Then_TheGatewayRefusesWith401()
    {
        if (_fixture.AuthMode != E2EAuthMode.Keycloak)
            throw new InvalidOperationException("The platform routes check requires E2E:AuthMode=Keycloak.");

        foreach (var path in new[] { "/api/v1/establishments/mine", "/api/v1/memberships", "/api/v1/acts", "/api/v1/documents?subjectId=" + Guid.NewGuid(), "/api/v1/verifications/professionals" })
            (await _fixture.SendAsync(HttpMethod.Get, path, authenticated: false)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized, path);
    }

    private async Task<HttpResponseMessage> SendAsync(string token, HttpMethod method, string path, object? body = null, bool idempotent = false, Guid? establishment = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (establishment is not null)
            request.Headers.TryAddWithoutValidation(EstablishmentHeader, establishment.ToString());
        if (idempotent)
            request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        if (body is not null)
            request.Content = new StringContent(JsonSerializer.Serialize(body, new JsonSerializerOptions(JsonSerializerDefaults.Web)), Encoding.UTF8, "application/json");
        return await _fixture.HttpClient.SendAsync(request);
    }

    /// <summary>Dépôt d'un justificatif (multipart) par la Gateway, avec une <c>Idempotency-Key</c>.</summary>
    private async Task<HttpResponseMessage> UploadAsync(string token, Guid? establishment, string kind, Guid subjectId)
    {
        var file = new ByteArrayContent(Pdf);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        var form = new MultipartFormDataContent { { file, "file", "justificatif.pdf" }, { new StringContent(kind), "kind" }, { new StringContent(subjectId.ToString()), "subjectId" } };
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/documents") { Content = form };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        if (establishment is not null)
            request.Headers.TryAddWithoutValidation(EstablishmentHeader, establishment.ToString());
        return await _fixture.HttpClient.SendAsync(request);
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync());

    /// <summary>Rejoue <paramref name="probe"/> jusqu'à ce qu'elle réponde vrai ou jusqu'à l'échéance (traitements asynchrones par les événements).</summary>
    private static async Task EventuallyAsync(string what, Func<Task<bool>> probe)
    {
        var deadline = DateTime.UtcNow + EventualTimeout;
        while (!await probe())
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException($"'{what}' did not happen within {EventualTimeout.TotalSeconds:0} s.");
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
    }

    /// <summary>Demande un nouveau jeton jusqu'à ce que <paramref name="expected"/> soit vrai sur ses claims (D7 : 30 s au plus en production).</summary>
    private async Task<string> RefreshUntilAsync(string email, Func<JsonElement, bool> expected, string claim)
    {
        var token = string.Empty;
        await EventuallyAsync($"claim '{claim}' in the token", async () =>
        {
            token = await _fixture.RequestProfessionalTokenAsync(email, Password);
            return expected(Claims(token));
        });
        return token;
    }

    private static JsonElement Claims(string jwt)
    {
        var payload = jwt.Split('.')[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + ((4 - (payload.Length % 4)) % 4), '=');
        return JsonSerializer.Deserialize<JsonElement>(Convert.FromBase64String(payload));
    }

    private static bool HasAdminRole(JsonElement claims, Guid establishmentId)
    {
        if (!claims.TryGetProperty("establishments", out var value))
            return false;
        var list = value.ValueKind == JsonValueKind.String ? JsonSerializer.Deserialize<JsonElement>(value.GetString()!) : value;
        return list.EnumerateArray().Any(entry =>
            entry.GetProperty("id").GetString() == establishmentId.ToString()
            && entry.GetProperty("roles").EnumerateArray().Any(role => role.GetString() == "establishment_admin"));
    }

    /// <summary>Crée le compte du professionnel dans le realm par l'API d'administration (client <c>healthy-staff-admin</c>, secret de développement).</summary>
    private static async Task CreateKeycloakUserAsync(string email)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        using var tokenResponse = await client.PostAsync($"{KeycloakBase}/realms/professionals/protocol/openid-connect/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = "healthy-staff-admin",
            ["client_secret"] = Setting("StaffAdminSecret", "healthy-staff-admin-dev-secret")
        }));
        tokenResponse.StatusCode.ShouldBe(HttpStatusCode.OK, "the healthy-staff-admin client must authenticate");
        var accessToken = (await ReadAsync(tokenResponse)).GetProperty("access_token").GetString()!;

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{KeycloakBase}/admin/realms/professionals/users")
        {
            Content = new StringContent(JsonSerializer.Serialize(new
            {
                username = email,
                email,
                firstName = "Kouassi",
                lastName = "Konan",
                enabled = true,
                emailVerified = true,
                credentials = new[] { new { type = "password", value = Password, temporary = false } }
            }), Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await client.SendAsync(request);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
    }

    /// <summary>Nombre de messages reçus par une adresse, lu par l'API de recherche de Mailpit.</summary>
    private static async Task<int> CountMailsAsync(string address)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        using var response = await client.GetAsync($"{MailpitBase}/api/v1/search?query={Uri.EscapeDataString("to:" + address)}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await ReadAsync(response)).GetProperty("messages_count").GetInt32();
    }
}
