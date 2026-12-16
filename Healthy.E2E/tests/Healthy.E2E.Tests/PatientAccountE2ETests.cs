using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests;

/// <summary>
/// CT-13-021 : comptes patients de bout en bout sur la pile complète (itération 13, D6 à D10). Un patient s'inscrit par le code SMS simulé de Keycloak,
/// complète son profil, accorde ses consentements, ajoute un proche, retire puis rétablit un consentement, demande la suppression de son compte puis
/// l'annule en se reconnectant ; un agent de support (realm <c>professionals</c> de développement) le retrouve par téléphone et change son numéro.
/// Les SMS envoyés par Notification sont lus par l'API de Mailpit (D8). Exige le mode Keycloak.
/// </summary>
[Collection(E2ECollection.Name)]
public sealed class PatientAccountE2ETests
{
    private const string ConsentVersion = "2026-12";
    private static readonly TimeSpan EventualTimeout = TimeSpan.FromSeconds(60);

    /// <summary>Attente bornée du claim <c>patient_id</c> après la création du profil (D6 : 30 s au plus).</summary>
    private static readonly TimeSpan ClaimTimeout = TimeSpan.FromSeconds(30);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly GatewayE2EFixture _fixture;

    public PatientAccountE2ETests(GatewayE2EFixture fixture) => _fixture = fixture;

    private static string Setting(string name, string defaultValue) =>
        Environment.GetEnvironmentVariable($"E2E__{name}") ?? defaultValue;

    private static string MailpitBase => Setting("MailpitBaseUrl", "http://localhost:8025").TrimEnd('/');

    [Fact]
    public async Task Given_NewPatient_When_RunningTheAccountJourney_Then_ProfileConsentsDependentAndDeletionCancellationWork()
    {
        RequireKeycloakMode();
        var phone = PatientOtpLogin.NewPhoneNumber();

        // 1. Inscription par OTP : le jeton n'a pas encore de patient_id ; un profil de moins de 18 ans est refusé (RG-003), le profil valide est créé.
        var session = await PatientOtpLogin.SignInWithTokensAsync(_fixture.KeycloakBaseUrl, phone);
        var token = session.AccessToken;
        Claims(token).TryGetProperty("patient_id", out _).ShouldBeFalse("the patient_id claim is set only after the profile exists");
        var underage = await SendAsync(token, HttpMethod.Put, "/api/v1/patients/me", Profile(DateTime.UtcNow.AddYears(-10)));
        underage.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await underage.Content.ReadAsStringAsync());
        (await ProblemCodeAsync(underage)).ShouldBe("patient.underage");

        var created = await SendAsync(token, HttpMethod.Put, "/api/v1/patients/me", Profile(new DateTime(1990, 5, 12)));
        created.StatusCode.ShouldBe(HttpStatusCode.OK, await created.Content.ReadAsStringAsync());
        var profile = await ReadAsync(created);
        var patientId = profile.GetProperty("id").GetGuid();
        profile.GetProperty("status").GetString().ShouldBe("active");

        // 2. Le claim patient_id est posé par la synchronisation de Patient (asynchrone) : rafraîchissement du jeton, attente bornée à 30 s.
        var refreshToken = session.RefreshToken;
        await EventuallyAsync("claim 'patient_id' in the token", ClaimTimeout, async () =>
        {
            var (status, tokens) = await PatientOtpLogin.RefreshAsync(_fixture.KeycloakBaseUrl, refreshToken);
            status.ShouldBe(HttpStatusCode.OK);
            (token, refreshToken) = (tokens!.AccessToken, tokens.RefreshToken);
            return Claims(token).TryGetProperty("patient_id", out var id) && id.GetString() == patientId.ToString();
        });

        // 3. Textes en vigueur (anonyme), puis consentements initiaux (RG-009) : consentsComplete passe à vrai.
        var requirements = await _fixture.SendAsync(HttpMethod.Get, "/api/v1/consents/requirements", authenticated: false);
        requirements.StatusCode.ShouldBe(HttpStatusCode.OK, await requirements.Content.ReadAsStringAsync());
        var required = (await ReadAsync(requirements)).GetProperty("items").EnumerateArray().ToList();
        foreach (var kind in new[] { "terms_of_use", "data_processing" })
            required.ShouldContain(item => item.GetProperty("kind").GetString() == kind && item.GetProperty("version").GetString() == ConsentVersion);
        (await ReadAsync(await SendAsync(token, HttpMethod.Get, "/api/v1/consents/me"))).GetProperty("consentsComplete").GetBoolean().ShouldBeFalse();
        var consentIds = new Dictionary<string, Guid>();
        foreach (var kind in new[] { "terms_of_use", "data_processing" })
        {
            var granted = await SendAsync(token, HttpMethod.Post, "/api/v1/consents", new { kind, version = ConsentVersion }, idempotent: true);
            granted.StatusCode.ShouldBe(HttpStatusCode.Created, await granted.Content.ReadAsStringAsync());
            consentIds[kind] = (await ReadAsync(granted)).GetProperty("id").GetGuid();
        }

        (await ReadAsync(await SendAsync(token, HttpMethod.Get, "/api/v1/consents/me"))).GetProperty("consentsComplete").GetBoolean().ShouldBeTrue();

        // 4. Proche : ajouté puis listé avec la relation.
        var dependent = await SendAsync(token, HttpMethod.Post, "/api/v1/patients/me/dependents",
            new { firstName = "Awa", lastName = "Kone", dateOfBirth = "2018-03-04", gender = "female", relationship = "child", legalRepresentative = true }, idempotent: true);
        dependent.StatusCode.ShouldBe(HttpStatusCode.Created, await dependent.Content.ReadAsStringAsync());
        var dependentId = (await ReadAsync(dependent)).GetProperty("id").GetGuid();
        var dependents = await ReadAsync(await SendAsync(token, HttpMethod.Get, "/api/v1/patients/me/dependents"));
        dependents.EnumerateArray().Select(d => d.GetProperty("id").GetGuid()).ShouldContain(dependentId);

        // 5. Retrait d'un consentement (historique conservé), puis rétablissement : un nouvel enregistrement actif.
        var revoked = await SendAsync(token, HttpMethod.Post, $"/api/v1/consents/{consentIds["data_processing"]}/revoke");
        revoked.StatusCode.ShouldBe(HttpStatusCode.OK, await revoked.Content.ReadAsStringAsync());
        (await ReadAsync(revoked)).GetProperty("revokedAt").ValueKind.ShouldNotBe(JsonValueKind.Null);
        (await ReadAsync(await SendAsync(token, HttpMethod.Get, "/api/v1/consents/me"))).GetProperty("consentsComplete").GetBoolean().ShouldBeFalse();
        var restored = await SendAsync(token, HttpMethod.Post, "/api/v1/consents", new { kind = "data_processing", version = ConsentVersion }, idempotent: true);
        restored.StatusCode.ShouldBe(HttpStatusCode.Created, await restored.Content.ReadAsStringAsync());
        var consents = await ReadAsync(await SendAsync(token, HttpMethod.Get, "/api/v1/consents/me"));
        consents.GetProperty("consentsComplete").GetBoolean().ShouldBeTrue();
        consents.GetProperty("items").EnumerateArray().Count(c => c.GetProperty("kind").GetString() == "data_processing").ShouldBeGreaterThanOrEqualTo(2);

        // 6. Suppression refusée tant qu'un proche n'a que ce représentant légal (RG-007, et son retrait l'est aussi), puis acceptée une fois un second responsable ajouté et le lien retiré.
        var blocked = await SendAsync(token, HttpMethod.Post, "/api/v1/patients/me/deletion-request");
        blocked.StatusCode.ShouldBe(HttpStatusCode.Conflict, await blocked.Content.ReadAsStringAsync());
        (await ProblemCodeAsync(blocked)).ShouldBe("patient.deletion_blocked_by_dependent");
        var refusedRemoval = await SendAsync(token, HttpMethod.Delete, $"/api/v1/patients/me/dependents/{dependentId}");
        refusedRemoval.StatusCode.ShouldBe(HttpStatusCode.Conflict, await refusedRemoval.Content.ReadAsStringAsync());
        (await ProblemCodeAsync(refusedRemoval)).ShouldBe("patient.last_legal_representative");

        // Un second représentant légal (compte patient désigné par son numéro, D3) permet le retrait du premier lien.
        var secondGuardianPhone = PatientOtpLogin.NewPhoneNumber();
        await RegisterAsync(secondGuardianPhone);
        var second = await SendAsync(token, HttpMethod.Post, $"/api/v1/patients/me/dependents/{dependentId}/guardians", new { phone = secondGuardianPhone, legalRepresentative = true }, idempotent: true);
        second.StatusCode.ShouldBe(HttpStatusCode.Created, await second.Content.ReadAsStringAsync());
        (await SendAsync(token, HttpMethod.Delete, $"/api/v1/patients/me/dependents/{dependentId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var deletion = await SendAsync(token, HttpMethod.Post, "/api/v1/patients/me/deletion-request");
        deletion.StatusCode.ShouldBe(HttpStatusCode.Accepted, await deletion.Content.ReadAsStringAsync());
        (await ReadAsync(deletion)).GetProperty("effectiveAt").GetDateTime().ShouldBeGreaterThan(DateTime.UtcNow.AddDays(29));

        // 7. Le SMS de suppression arrive dans Mailpit (D8), sans autre contenu que la date d'effet et le moyen d'annuler.
        var smsText = await WaitForSmsAsync(phone);
        smsText.Length.ShouldBeLessThanOrEqualTo(160);
        smsText.ShouldAllBe(c => c < 128);

        // 8. Sessions révoquées : le jeton de rafraîchissement est refusé ; la reconnexion par OTP puis la première requête annulent la demande (D10).
        await EventuallyAsync("session revocation", EventualTimeout, async () =>
            (await PatientOtpLogin.RefreshAsync(_fixture.KeycloakBaseUrl, refreshToken)).Status == HttpStatusCode.BadRequest);
        var reconnected = await PatientOtpLogin.SignInAsync(_fixture.KeycloakBaseUrl, phone);
        var after = await SendAsync(reconnected, HttpMethod.Get, "/api/v1/patients/me");
        after.StatusCode.ShouldBe(HttpStatusCode.OK, await after.Content.ReadAsStringAsync());
        var cancelled = await ReadAsync(after);
        cancelled.GetProperty("status").GetString().ShouldBe("active");
        cancelled.GetProperty("deletionCancelledAt").ValueKind.ShouldBe(JsonValueKind.String);
    }

    [Fact]
    public async Task Given_RegisteredPatient_When_SupportChangesThePhone_Then_BothNumbersGetAnSmsAndOldSessionsAreRefused()
    {
        RequireKeycloakMode();
        var phone = PatientOtpLogin.NewPhoneNumber();
        var otherPhone = PatientOtpLogin.NewPhoneNumber();
        var newPhone = PatientOtpLogin.NewPhoneNumber();
        var (patientId, session) = await RegisterAsync(phone);
        var (otherPatientId, _) = await RegisterAsync(otherPhone);
        var support = await _fixture.RequestProfessionalTokenAsync("platform-support", "pro-dev-password");

        // 1. Recherche par téléphone exact : fiche administrative, téléphone masqué sauf les deux derniers chiffres (RG-019) ; aucun résultat partiel.
        var found = await SendAsync(support, HttpMethod.Get, $"/api/v1/support/accounts?phone={Uri.EscapeDataString(phone)}");
        found.StatusCode.ShouldBe(HttpStatusCode.OK, await found.Content.ReadAsStringAsync());
        var items = (await ReadAsync(found)).GetProperty("items").EnumerateArray().ToList();
        items.Count.ShouldBe(1);
        items[0].GetProperty("id").GetGuid().ShouldBe(patientId);
        var masked = items[0].GetProperty("phoneMasked").GetString()!;
        masked.ShouldNotBe(phone);
        masked.ShouldEndWith(phone[^2..]);
        masked.ShouldNotContain(phone[..^2]);
        // Recherche exacte (RG-019) : un numéro tronqué n'est pas un E.164 valide (400), un numéro valide inconnu ne renvoie rien.
        var partial = await SendAsync(support, HttpMethod.Get, $"/api/v1/support/accounts?phone={Uri.EscapeDataString(phone[..^3])}");
        partial.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var otherDigit = (char)('0' + (phone[^1] - '0' + 1) % 10);
        var unknown = await SendAsync(support, HttpMethod.Get, $"/api/v1/support/accounts?phone={Uri.EscapeDataString(phone[..^1] + otherDigit)}");
        unknown.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync(unknown)).GetProperty("items").GetArrayLength().ShouldBe(0);
        var account = await SendAsync(support, HttpMethod.Get, $"/api/v1/support/accounts/{patientId}");
        account.StatusCode.ShouldBe(HttpStatusCode.OK, await account.Content.ReadAsStringAsync());
        (await account.Content.ReadAsStringAsync()).ShouldNotContain(phone);

        // 2. Un patient n'accède pas au support (POL-193).
        (await SendAsync(session.AccessToken, HttpMethod.Get, $"/api/v1/support/accounts?phone={Uri.EscapeDataString(phone)}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // 3. Numéro d'un autre compte actif : 409 (US-018 critère 3).
        var duplicate = await SendAsync(support, HttpMethod.Post, $"/api/v1/support/accounts/{patientId}/phone",
            new { newPhone = otherPhone, identityCheck = "e2e: date de naissance et dernier rendez-vous" });
        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict, await duplicate.Content.ReadAsStringAsync());
        (await ProblemCodeAsync(duplicate)).ShouldBe("patient.phone_already_used");
        otherPatientId.ShouldNotBe(patientId);

        // 4. Changement de numéro : profil mis à jour, SMS à l'ancien et au nouveau numéro (RG-080), anciennes sessions refusées.
        var changed = await SendAsync(support, HttpMethod.Post, $"/api/v1/support/accounts/{patientId}/phone",
            new { newPhone, identityCheck = "e2e: date de naissance et dernier rendez-vous" });
        changed.StatusCode.ShouldBe(HttpStatusCode.OK, await changed.Content.ReadAsStringAsync());
        // La réponse destinée au support ne porte que le numéro masqué (deux derniers chiffres).
        var maskedNew = (await ReadAsync(changed)).GetProperty("phone").GetString()!;
        maskedNew.ShouldNotBe(newPhone);
        maskedNew.ShouldEndWith(newPhone[^2..]);
        (await WaitForSmsAsync(phone)).Length.ShouldBeLessThanOrEqualTo(160);
        (await WaitForSmsAsync(newPhone)).Length.ShouldBeLessThanOrEqualTo(160);
        await EventuallyAsync("old session revoked", EventualTimeout, async () =>
            (await PatientOtpLogin.RefreshAsync(_fixture.KeycloakBaseUrl, session.RefreshToken)).Status == HttpStatusCode.BadRequest);

        // 5. Connexion avec le nouveau numéro : même compte patient.
        var token = await PatientOtpLogin.SignInAsync(_fixture.KeycloakBaseUrl, newPhone);
        var me = await SendAsync(token, HttpMethod.Get, "/api/v1/patients/me");
        me.StatusCode.ShouldBe(HttpStatusCode.OK, await me.Content.ReadAsStringAsync());
        var current = await ReadAsync(me);
        current.GetProperty("id").GetGuid().ShouldBe(patientId);
        current.GetProperty("phone").GetString().ShouldBe(newPhone);
    }

    [Fact]
    public async Task Given_PatientAccountRoutes_When_CalledWithoutToken_Then_TheGatewayRefusesWith401()
    {
        RequireKeycloakMode();

        foreach (var path in new[] { "/api/v1/patients/me", "/api/v1/consents/me", "/api/v1/support/accounts?phone=%2B2250700000000" })
            (await _fixture.SendAsync(HttpMethod.Get, path, authenticated: false)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized, path);
    }

    private void RequireKeycloakMode()
    {
        if (_fixture.AuthMode != E2EAuthMode.Keycloak)
            throw new InvalidOperationException("The patient account journey requires E2E:AuthMode=Keycloak.");
    }

    /// <summary>Inscrit un patient (OTP, profil) et attend son claim <c>patient_id</c> ; renvoie l'identifiant et la session.</summary>
    private async Task<(Guid PatientId, PatientOtpLogin.Tokens Session)> RegisterAsync(string phone)
    {
        var session = await PatientOtpLogin.SignInWithTokensAsync(_fixture.KeycloakBaseUrl, phone);
        var created = await SendAsync(session.AccessToken, HttpMethod.Put, "/api/v1/patients/me", Profile(new DateTime(1985, 1, 20)));
        created.StatusCode.ShouldBe(HttpStatusCode.OK, await created.Content.ReadAsStringAsync());
        var patientId = (await ReadAsync(created)).GetProperty("id").GetGuid();
        var current = session;
        await EventuallyAsync("claim 'patient_id' in the token", ClaimTimeout, async () =>
        {
            var (status, tokens) = await PatientOtpLogin.RefreshAsync(_fixture.KeycloakBaseUrl, current.RefreshToken);
            status.ShouldBe(HttpStatusCode.OK);
            current = tokens!;
            return Claims(current.AccessToken).TryGetProperty("patient_id", out var id) && id.GetString() == patientId.ToString();
        });
        return (patientId, current);
    }

    private static object Profile(DateTime dateOfBirth) => new
    {
        firstName = "Aminata",
        lastName = "Traore",
        dateOfBirth = dateOfBirth.ToString("yyyy-MM-dd"),
        gender = "female",
        email = "aminata.e2e@e2e.seneya.local",
        communeCode = "cocody",
        address = "Rue des Jardins, Cocody",
        emergencyContact = new { name = "Moussa Traore", phone = "+2250700000099" }
    };

    private async Task<HttpResponseMessage> SendAsync(string token, HttpMethod method, string path, object? body = null, bool idempotent = false)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (idempotent)
            request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        if (body is not null)
            request.Content = new StringContent(JsonSerializer.Serialize(body, JsonOptions), Encoding.UTF8, "application/json");
        return await _fixture.HttpClient.SendAsync(request);
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync());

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

    /// <summary>Rejoue <paramref name="probe"/> jusqu'à ce qu'elle réponde vrai ou jusqu'à l'échéance (traitements asynchrones par les événements).</summary>
    private static async Task EventuallyAsync(string what, TimeSpan timeout, Func<Task<bool>> probe)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (!await probe())
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException($"'{what}' did not happen within {timeout.TotalSeconds:0} s.");
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
    }

    private static JsonElement Claims(string jwt)
    {
        var payload = jwt.Split('.')[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + ((4 - (payload.Length % 4)) % 4), '=');
        return JsonSerializer.Deserialize<JsonElement>(Convert.FromBase64String(payload));
    }

    /// <summary>
    /// Attend le SMS déposé par Notification dans Mailpit pour ce numéro (destinataire <c>&lt;numéro sans +&gt;@sms.seneya.local</c>, objet « SMS ») et
    /// renvoie son texte brut. Mailpit apparie <c>to:</c> par sous-chaîne : la forme avec ou sans « + » est trouvée.
    /// </summary>
    private static async Task<string> WaitForSmsAsync(string phone)
    {
        var address = $"{phone.TrimStart('+')}@sms.seneya.local";
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        var text = string.Empty;
        await EventuallyAsync($"SMS to {phone[..^4]}**** in Mailpit", EventualTimeout, async () =>
        {
            using var search = await client.GetAsync($"{MailpitBase}/api/v1/search?query={Uri.EscapeDataString("to:" + address)}");
            search.StatusCode.ShouldBe(HttpStatusCode.OK);
            var messages = (await ReadAsync(search)).GetProperty("messages").EnumerateArray().ToList();
            if (messages.Count == 0)
                return false;
            messages[0].GetProperty("Subject").GetString().ShouldBe("SMS");
            using var message = await client.GetAsync($"{MailpitBase}/api/v1/message/{messages[0].GetProperty("ID").GetString()}");
            message.StatusCode.ShouldBe(HttpStatusCode.OK);
            text = (await ReadAsync(message)).GetProperty("Text").GetString()?.Trim() ?? string.Empty;
            return true;
        });
        text.ShouldNotBeNullOrWhiteSpace();
        return text;
    }
}
