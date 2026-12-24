using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Healthy.E2E.Tests.Seed;
using Shouldly;

namespace Healthy.E2E.Tests;

/// <summary>
/// Publie, par l'API de la Gateway, un praticien neuf (compte Keycloak, profil, justificatifs, établissement, site, acte réservable en ligne) et offre les
/// appels HTTP et attentes bornées communs aux parcours qui en ont besoin (agenda, réservation). Les traitements par événement sont attendus par sondage
/// borné (<see cref="SeedWait"/>), jamais par une pause fixe. Exige le mode Keycloak.
/// </summary>
public sealed class ProfessionalPublisher
{
    private const string EstablishmentHeader = "X-Establishment-Id";

    /// <summary>Mot de passe des comptes de praticiens créés.</summary>
    public const string Password = "e2e-pro-password-1";

    private static readonly byte[] Pdf = "%PDF-1.7\n1 0 obj\n<<>>\nendobj\n"u8.ToArray();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly GatewayE2EFixture _fixture;

    public ProfessionalPublisher(GatewayE2EFixture fixture) => _fixture = fixture;

    private static string Setting(string name, string defaultValue) => Environment.GetEnvironmentVariable($"E2E__{name}") ?? defaultValue;

    private static string KeycloakBase => Setting("KeycloakBaseUrl", "http://localhost:8080").TrimEnd('/');

    /// <summary>Praticien publié : jeton, identifiants, nom de famille unique et adresse du compte.</summary>
    public sealed record Practitioner(string Token, Guid ProfessionalId, Guid EstablishmentId, Guid SiteId, string LastName, string Email);

    /// <summary>Praticien neuf et vérifié, sans établissement : adresse, nom de famille unique, identifiant et jeton portant <c>professional_id</c>.</summary>
    public async Task<(string Email, string LastName, Guid ProfessionalId, string Token)> CreateVerifiedProfessionalAsync()
    {
        var (email, lastName) = await CreateAccountAsync();
        var (professionalId, token) = await CompleteVerificationAsync(email, lastName, await _fixture.RequestProfessionalTokenAsync(email, Password));
        return (email, lastName, professionalId, token);
    }

    /// <summary>Compte neuf du realm <c>professionals</c>, avec le seul mot de passe (aucun second facteur).</summary>
    public static async Task<(string Email, string LastName)> CreateAccountAsync()
    {
        // Nom unique, lettres seulement : la recherche textuelle le retrouve sans ambiguïté.
        var lastName = "Plages" + new string(Guid.NewGuid().ToString("N")[..8].Select(c => (char)(c <= '9' ? 'k' + (c - '0') : 'a' + (c - 'a'))).ToArray());
        var email = $"dr.agenda.{Guid.NewGuid():N}@e2e.seneya.local";
        await CreateKeycloakUserAsync(email, lastName);
        return (email, lastName);
    }

    /// <summary>Profil, justificatifs, soumission et vérification d'un compte neuf.</summary>
    public async Task<(Guid ProfessionalId, string Token)> CompleteVerificationAsync(string email, string lastName, string token)
    {
        var profile = await SendAsync(token, HttpMethod.Put, "/api/v1/professionals/me", new
        {
            firstName = "Agenda",
            lastName,
            profession = "medecin",
            specialtyCodes = new[] { "medecine-generale" },
            orderNumber = "CI-E2E-" + Guid.NewGuid().ToString("N")[..6]
        });
        profile.StatusCode.ShouldBe(HttpStatusCode.OK, await profile.Content.ReadAsStringAsync());
        var professionalId = (await ReadAsync(profile)).GetProperty("id").GetGuid();
        token = await RefreshUntilAsync(email, claims => claims.TryGetProperty("professional_id", out var id) && id.GetString() == professionalId.ToString());

        foreach (var kind in new[] { "diploma", "identity", "order_registration" })
            (await UploadAsync(token, null, kind, professionalId)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await EventuallyAsync("professional submission", async () => (await SendAsync(token, HttpMethod.Post, "/api/v1/professionals/me/submit")).StatusCode == HttpStatusCode.OK);

        var verifier = await _fixture.RequestProfessionalTokenAsync("platform-verifier", "pro-dev-password");
        await EventuallyAsync("professional verification", async () => (await SendAsync(verifier, HttpMethod.Post, $"/api/v1/professionals/{professionalId}/verify")).StatusCode == HttpStatusCode.OK);
        return (professionalId, token);
    }

    /// <summary>Publie un praticien neuf, jeton portant les rôles <c>establishment_admin</c> et <c>practitioner</c> de son établissement.</summary>
    public async Task<Practitioner> PublishPractitionerAsync()
    {
        var (email, lastName, professionalId, token) = await CreateVerifiedProfessionalAsync();
        var verifier = await _fixture.RequestProfessionalTokenAsync("platform-verifier", "pro-dev-password");

        var establishment = await SendAsync(token, HttpMethod.Post, "/api/v1/establishments",
            new { name = $"Cabinet {lastName}", kind = "practice", legalId = "CI-E2E-" + Guid.NewGuid().ToString("N")[..8], phone = "+2250700000000" }, idempotent: true);
        establishment.StatusCode.ShouldBe(HttpStatusCode.Created, await establishment.Content.ReadAsStringAsync());
        var establishmentId = (await ReadAsync(establishment)).GetProperty("id").GetGuid();
        token = await RefreshUntilAsync(email, claims => HasRole(claims, establishmentId, "establishment_admin"));

        var site = await SendAsync(token, HttpMethod.Post, $"/api/v1/establishments/{establishmentId}/sites",
            new { name = "Site principal", communeCode = "cocody", landmark = "Face a la pharmacie", openingHours = new { monday = new[] { "08:00-17:00" } } },
            idempotent: true, establishment: establishmentId);
        site.StatusCode.ShouldBe(HttpStatusCode.Created, await site.Content.ReadAsStringAsync());
        var siteId = (await ReadAsync(site)).GetProperty("id").GetGuid();
        (await UploadAsync(token, establishmentId, "establishment_authorisation", establishmentId)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await EventuallyAsync("establishment submission", async () =>
            (await SendAsync(token, HttpMethod.Post, $"/api/v1/establishments/{establishmentId}/submit", establishment: establishmentId)).StatusCode == HttpStatusCode.OK);

        var act = await SendAsync(token, HttpMethod.Post, "/api/v1/acts",
            new { professionalId, label = "Consultation", durationMinutes = 30, feeXof = 15000, depositXof = 0, cmuCovered = false, onlineBooking = true },
            idempotent: true, establishment: establishmentId);
        act.StatusCode.ShouldBe(HttpStatusCode.Created, await act.Content.ReadAsStringAsync());

        await EventuallyAsync("establishment verification", async () => (await SendAsync(verifier, HttpMethod.Post, $"/api/v1/establishments/{establishmentId}/verify")).StatusCode == HttpStatusCode.OK);
        await EventuallyAsync("published establishment", async () =>
            (await ReadAsync(await SendAsync(token, HttpMethod.Get, $"/api/v1/establishments/{establishmentId}", establishment: establishmentId))).GetProperty("status").GetString() == "published");

        // Le jeton doit porter le rôle de praticien de l'établissement (en-tête X-Establishment-Id validé par la Gateway).
        token = await RefreshUntilAsync(email, claims => HasRole(claims, establishmentId, "establishment_admin") && HasRole(claims, establishmentId, "practitioner"));
        return new Practitioner(token, professionalId, establishmentId, siteId, lastName, email);
    }

    /// <summary>
    /// Attend la fiche publiée du praticien dans l'annuaire (acte et lieu projetés) et renvoie l'identifiant de son acte. La publication dans la projection
    /// <c>listings</c> d'Appointment (<c>directory.listing-changed</c>, D8) est attendue séparément par <see cref="SlotsAsync"/> avec <c>untilNotEmpty</c>.
    /// </summary>
    public async Task<Guid> WaitForPublishedActAsync(Practitioner practitioner)
    {
        var fiche = await SeedWait.UntilAsync(
            "the professional page lists the act and the site",
            async () =>
            {
                var response = await GetAnonymousAsync($"/api/v1/directory/professionals/{practitioner.ProfessionalId}");
                return response.StatusCode == HttpStatusCode.OK ? await ReadAsync(response) : default;
            },
            page => page.ValueKind == JsonValueKind.Object && page.GetProperty("acts").GetArrayLength() > 0 && page.GetProperty("practiceSites").GetArrayLength() > 0,
            _ => "page not published or empty");
        fiche.GetProperty("practiceSites").EnumerateArray().Single().GetProperty("id").GetGuid().ShouldBe(practitioner.SiteId);
        return fiche.GetProperty("acts").EnumerateArray().Single().GetProperty("id").GetGuid();
    }

    /// <summary>Crée une plage réservable en ligne ; les projections d'Appointment (acte, appartenance, site) arrivent par événements : création reprise par sondage borné.</summary>
    public async Task<HttpResponseMessage> CreateRuleAsync(Practitioner practitioner, Guid actId, DateTime day, string startTime = "08:00", string endTime = "12:00")
    {
        var weekday = day.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)day.DayOfWeek;
        var rule = new { professionalId = practitioner.ProfessionalId, siteId = practitioner.SiteId, weekday, startTime, endTime, actIds = new[] { actId }, onlineBooking = true };
        return await SeedWait.UntilAsync(
            "Appointment projections ready for the first rule",
            () => SendAsync(practitioner.Token, HttpMethod.Post, "/api/v1/availability-rules", rule, idempotent: true, establishment: practitioner.EstablishmentId),
            response => response.StatusCode is not (HttpStatusCode.BadRequest or HttpStatusCode.NotFound),
            response => $"{(int)response.StatusCode}");
    }

    /// <summary>Créneau public (identifiant de contrôle, début, fin).</summary>
    public sealed record SlotRow(Guid Id, DateTimeOffset Start, DateTimeOffset End);

    /// <summary>
    /// Créneaux publics d'un praticien. Depuis D8, rien n'est servi tant que la fiche n'est pas publiée dans la projection <c>listings</c> : avec
    /// <paramref name="untilNotEmpty"/>, la lecture est reprise par sondage borné jusqu'à l'apparition d'au moins un créneau.
    /// </summary>
    public async Task<List<SlotRow>> SlotsAsync(Guid professionalId, Guid actId, DateTimeOffset from, DateTimeOffset to, bool untilNotEmpty = false)
    {
        async Task<List<SlotRow>> ReadOnceAsync()
        {
            var response = await GetAnonymousAsync(
                $"/api/v1/slots?professionalId={professionalId}&actId={actId}&from={Uri.EscapeDataString(from.UtcDateTime.ToString("O"))}&to={Uri.EscapeDataString(to.UtcDateTime.ToString("O"))}");
            response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            return (await ReadAsync(response)).EnumerateArray().Select(s => new SlotRow(s.GetProperty("id").GetGuid(), s.GetProperty("start").GetDateTimeOffset(), s.GetProperty("end").GetDateTimeOffset())).ToList();
        }

        return untilNotEmpty
            ? await SeedWait.UntilAsync("the listing is published so the slots are served (directory.listing-changed, D8)", ReadOnceAsync, slots => slots.Count > 0, _ => "no slot served yet")
            : await ReadOnceAsync();
    }

    /// <summary>GET anonyme par la Gateway ; la limitation de débit (429) est attendue puis la requête reprise.</summary>
    public async Task<HttpResponseMessage> GetAnonymousAsync(string path)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var response = await _fixture.SendAsync(HttpMethod.Get, path, authenticated: false);
            if (response.StatusCode != HttpStatusCode.TooManyRequests)
                return response;
            await Task.Delay(TimeSpan.FromSeconds(61));
        }

        throw new TimeoutException($"'{path}' stayed rate-limited.");
    }

    /// <summary>
    /// Inscrit un patient neuf (code SMS lu par le simulateur, profil) et attend le claim <c>patient_id</c> posé par la synchronisation d'identité (asynchrone) ;
    /// renvoie l'identifiant du patient et un jeton du realm <c>patients</c> qui le porte. Les consentements en vigueur sont accordés : sans celui au traitement des
    /// données, la réservation est refusée (itération 16, voir <see cref="WhenEligibleAsync"/> pour attendre sa projection).
    /// </summary>
    public async Task<(Guid PatientId, string Token)> RegisterPatientAsync(string? phone = null)
    {
        var session = await PatientOtpLogin.SignInWithTokensAsync(_fixture.KeycloakBaseUrl, phone ?? PatientOtpLogin.NewPhoneNumber());
        var created = await SendAsync(session.AccessToken, HttpMethod.Put, "/api/v1/patients/me", new
        {
            firstName = "Aminata",
            lastName = "Traore",
            dateOfBirth = "1985-01-20",
            gender = "female",
            email = "aminata.e2e@e2e.seneya.local",
            communeCode = "cocody",
            address = "Rue des Jardins, Cocody",
            emergencyContact = new { name = "Moussa Traore", phone = "+2250700000099" }
        });
        created.StatusCode.ShouldBe(HttpStatusCode.OK, await created.Content.ReadAsStringAsync());
        var patientId = (await ReadAsync(created)).GetProperty("id").GetGuid();
        var current = session;
        await SeedWait.UntilAsync(
            "claim 'patient_id' in the token",
            async () =>
            {
                var (status, tokens) = await PatientOtpLogin.RefreshAsync(_fixture.KeycloakBaseUrl, current.RefreshToken);
                status.ShouldBe(HttpStatusCode.OK);
                current = tokens!;
                return Claims(current.AccessToken).TryGetProperty("patient_id", out var id) && id.GetString() == patientId.ToString();
            },
            reached => reached,
            _ => "claim absent",
            timeout: TimeSpan.FromSeconds(30));
        var token = PatientOtpLogin.Track(_fixture.Tokens, _fixture.KeycloakBaseUrl, current);
        await GrantConsentAsync(token, "terms_of_use");
        await GrantConsentAsync(token, "data_processing");
        return (patientId, token);
    }

    /// <summary>Accorde la version en vigueur d'un consentement et renvoie son identifiant.</summary>
    public async Task<Guid> GrantConsentAsync(string token, string kind)
    {
        var requirements = await SendAsync(token, HttpMethod.Get, "/api/v1/consents/requirements");
        requirements.StatusCode.ShouldBe(HttpStatusCode.OK, await requirements.Content.ReadAsStringAsync());
        var version = (await ReadAsync(requirements)).GetProperty("items").EnumerateArray()
            .Single(i => i.GetProperty("kind").GetString() == kind).GetProperty("version").GetString();
        var granted = await SendAsync(token, HttpMethod.Post, "/api/v1/consents", new { kind, version }, idempotent: true);
        granted.StatusCode.ShouldBe(HttpStatusCode.Created, await granted.Content.ReadAsStringAsync());
        return (await ReadAsync(granted)).GetProperty("id").GetGuid();
    }

    /// <summary>
    /// Reprend une écriture tant qu'Appointment la refuse faute d'avoir encore reçu le consentement ou le profil (projections asynchrones). <paramref name="send"/>
    /// doit porter une <c>Idempotency-Key</c> neuve à chaque appel : le refus est mémorisé sous la clé.
    /// </summary>
    public static Task<HttpResponseMessage> WhenEligibleAsync(Func<Task<HttpResponseMessage>> send) =>
        SeedWait.UntilAsync(
            "Appointment knows the consent and the profile of the patient",
            send,
            response => response.StatusCode != HttpStatusCode.Conflict || response.Content.ReadAsStringAsync().GetAwaiter().GetResult() is var body
                && !body.Contains("appointment.consent_required", StringComparison.Ordinal) && !body.Contains("appointment.profile_incomplete", StringComparison.Ordinal),
            response => $"{(int)response.StatusCode}");

    // ---- HTTP, attentes, comptes ------------------------------------------------------------------------------------------------------------------

    public async Task<HttpResponseMessage> SendAsync(string token, HttpMethod method, string path, object? body = null, bool idempotent = false, Guid? establishment = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await _fixture.Tokens.CurrentAsync(token));
        if (establishment is not null)
            request.Headers.TryAddWithoutValidation(EstablishmentHeader, establishment.ToString());
        if (idempotent)
            request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        if (body is not null)
            request.Content = new StringContent(JsonSerializer.Serialize(body, JsonOptions), Encoding.UTF8, "application/json");
        return await _fixture.HttpClient.SendAsync(request);
    }

    private async Task<HttpResponseMessage> UploadAsync(string token, Guid? establishment, string kind, Guid subjectId)
    {
        var file = new ByteArrayContent(Pdf);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        var form = new MultipartFormDataContent { { file, "file", "justificatif.pdf" }, { new StringContent(kind), "kind" }, { new StringContent(subjectId.ToString()), "subjectId" } };
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/documents") { Content = form };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await _fixture.Tokens.CurrentAsync(token));
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        if (establishment is not null)
            request.Headers.TryAddWithoutValidation(EstablishmentHeader, establishment.ToString());
        return await _fixture.HttpClient.SendAsync(request);
    }

    public static async Task<JsonElement> ReadAsync(HttpResponseMessage response) => JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync());

    /// <summary>Sondage borné (90 s, <see cref="SeedWait"/>) d'un traitement asynchrone par événement.</summary>
    public static Task EventuallyAsync(string what, Func<Task<bool>> probe) =>
        SeedWait.UntilAsync(what, probe, reached => reached, _ => "not reached");

    private async Task<string> RefreshUntilAsync(string email, Func<JsonElement, bool> expected)
    {
        var token = string.Empty;
        await EventuallyAsync($"expected claim in the token of {email}", async () =>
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

    private static bool HasRole(JsonElement claims, Guid establishmentId, string role)
    {
        if (!claims.TryGetProperty("establishments", out var value))
            return false;
        var list = value.ValueKind == JsonValueKind.String ? JsonSerializer.Deserialize<JsonElement>(value.GetString()!) : value;
        return list.EnumerateArray().Any(entry =>
            entry.GetProperty("id").GetString() == establishmentId.ToString()
            && entry.GetProperty("roles").EnumerateArray().Any(r => r.GetString() == role));
    }

    private static async Task CreateKeycloakUserAsync(string email, string lastName)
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
                firstName = "Agenda",
                lastName,
                enabled = true,
                emailVerified = true,
                credentials = new[] { new { type = "password", value = Password, temporary = false } }
            }), Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await client.SendAsync(request);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
    }
}
