using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Healthy.E2E.Tests.Seed;
using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests;

/// <summary>
/// CT-15-017 (itération 15) : parcours « disponibilités » de bout en bout sur la pile complète. Un praticien neuf est publié (compte, profil, justificatifs,
/// établissement, site, acte), crée une plage (chevauchement refusé), la recherche anonyme le trie par disponibilité et la fiche montre ses créneaux ; il bloque la
/// journée, les créneaux disparaissent puis reviennent à la levée. Vérifie aussi, de bout en bout, US-020 c2 (tri par disponibilité) et US-022 c2 (filtre
/// « disponible avant »). La propagation de <c>appointment.slots-changed</c> vers Directory est asynchrone : chaque lecture est attendue par sondage borné
/// (<see cref="SeedWait"/>), jamais par une pause fixe. Exige le mode Keycloak.
/// </summary>
[Collection(E2ECollection.Name)]
public sealed class AgendaJourneyE2ETests
{
    private const string EstablishmentHeader = "X-Establishment-Id";
    private const string Password = "e2e-pro-password-1";

    private static readonly byte[] Pdf = "%PDF-1.7\n1 0 obj\n<<>>\nendobj\n"u8.ToArray();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly GatewayE2EFixture _fixture;

    public AgendaJourneyE2ETests(GatewayE2EFixture fixture) => _fixture = fixture;

    private static string Setting(string name, string defaultValue) => Environment.GetEnvironmentVariable($"E2E__{name}") ?? defaultValue;

    private static string KeycloakBase => Setting("KeycloakBaseUrl", "http://localhost:8080").TrimEnd('/');

    [Fact]
    public async Task Given_APublishedPractitioner_When_CreatingARuleAndABlock_Then_TheSearchSortsByAvailabilityAndTheSlotsAppearAndDisappear()
    {
        if (_fixture.AuthMode != E2EAuthMode.Keycloak)
            throw new InvalidOperationException("The agenda journey requires E2E:AuthMode=Keycloak.");

        var (token, professionalId, establishmentId, siteId, lastName) = await PublishPractitionerAsync();

        // Directory : acte et lieu publiés (attente de la projection), identifiants lus sur la fiche.
        var fiche = await SeedWait.UntilAsync(
            "the professional page lists the act and the site",
            async () =>
            {
                var response = await GetAnonymousAsync($"/api/v1/directory/professionals/{professionalId}");
                return response.StatusCode == HttpStatusCode.OK ? await ReadAsync(response) : default;
            },
            page => page.ValueKind == JsonValueKind.Object && page.GetProperty("acts").GetArrayLength() > 0 && page.GetProperty("practiceSites").GetArrayLength() > 0,
            _ => "page not published or empty");
        var actId = fiche.GetProperty("acts").EnumerateArray().Single().GetProperty("id").GetGuid();
        fiche.GetProperty("practiceSites").EnumerateArray().Single().GetProperty("id").GetGuid().ShouldBe(siteId);

        // Sans plage : aucun créneau, aucune prochaine disponibilité.
        (await SlotsAsync(professionalId, actId, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(3))).ShouldBeEmpty();

        // 1. Plage du lendemain (08:00-12:00, réservable en ligne) ; la même plage est refusée (chevauchement, RG-033).
        var tomorrow = DateTime.UtcNow.Date.AddDays(1);
        var weekday = tomorrow.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)tomorrow.DayOfWeek;
        var rule = new { professionalId, siteId, weekday, startTime = "08:00", endTime = "12:00", actIds = new[] { actId }, onlineBooking = true };
        // Les projections d'Appointment (acte, appartenance, site) arrivent par événements : 400 ou 404 jusque-là, la création est reprise (sondage borné).
        var created = await SeedWait.UntilAsync(
            "Appointment projections ready for the first rule",
            () => SendAsync(token, HttpMethod.Post, "/api/v1/availability-rules", rule, idempotent: true, establishment: establishmentId),
            response => response.StatusCode is not (HttpStatusCode.BadRequest or HttpStatusCode.NotFound),
            response => $"{(int)response.StatusCode}");
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var overlap = await SendAsync(token, HttpMethod.Post, "/api/v1/availability-rules", rule, idempotent: true, establishment: establishmentId);
        overlap.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await overlap.Content.ReadAsStringAsync()).ShouldContain("appointment.availability_overlap");

        // 2. Créneaux publics (calcul à la demande, immédiat) : huit créneaux de 30 minutes demain de 08:00 à 12:00.
        var windowFrom = new DateTimeOffset(tomorrow, TimeSpan.Zero);
        var windowTo = windowFrom.AddDays(1);
        var slots = await SlotsAsync(professionalId, actId, windowFrom, windowTo);
        slots.Count.ShouldBe(8);
        slots[0].Start.ShouldBe(windowFrom.AddHours(8));
        slots.ShouldAllBe(s => s.End - s.Start == TimeSpan.FromMinutes(30));

        // 3. Directory (asynchrone) : la prochaine disponibilité de la fiche est le premier créneau ; la recherche anonyme la porte aussi.
        var first = slots[0].Start;
        var item = await SeedWait.UntilAsync(
            "the anonymous search carries the next availability of the new practitioner",
            async () => await FindAsync($"q={lastName}", professionalId),
            found => found?.NextAvailableAt == first,
            found => found is null ? "not in the search" : $"nextAvailableAt={found.NextAvailableAt:O}");
        item!.NextAvailableAt.ShouldBe(first);

        // US-020 c2 : tri par disponibilité sur la page d'une commune (dates croissantes, sans disponibilité en dernier).
        var sorted = await SearchAsync("sort=availability&commune=cocody&pageSize=100");
        var dates = sorted.Select(e => e.NextAvailableAt).ToList();
        var firstNull = dates.FindIndex(d => d is null);
        if (firstNull >= 0)
            dates.Skip(firstNull).All(d => d is null).ShouldBeTrue("entries without a next availability come last");
        var dated = dates.Where(d => d is not null).Select(d => d!.Value).ToList();
        dated.ShouldBe(dated.Order().ToList());

        // US-022 c2 : « disponible avant » est strict (le premier créneau n'est pas antérieur à lui-même).
        (await FindAsync($"q={lastName}&availableBefore={Uri.EscapeDataString(first.AddMinutes(1).UtcDateTime.ToString("O"))}", professionalId)).ShouldNotBeNull();
        (await FindAsync($"q={lastName}&availableBefore={Uri.EscapeDataString(first.UtcDateTime.ToString("O"))}", professionalId)).ShouldBeNull();

        // 4. Blocage de la journée : les créneaux disparaissent, la prochaine disponibilité recule à la semaine suivante.
        var block = await SendAsync(token, HttpMethod.Post, "/api/v1/slots/block",
            new { professionalId, from = windowFrom.UtcDateTime.ToString("O"), to = windowTo.UtcDateTime.ToString("O"), reason = "E2E blocage" }, idempotent: true, establishment: establishmentId);
        block.StatusCode.ShouldBe(HttpStatusCode.Created, await block.Content.ReadAsStringAsync());
        var blockId = (await ReadAsync(block)).GetProperty("id").GetGuid();
        (await SlotsAsync(professionalId, actId, windowFrom, windowTo)).ShouldBeEmpty();

        var moved = await SeedWait.UntilAsync(
            "the next availability moves past the blocked day",
            async () => await FindAsync($"q={lastName}", professionalId),
            found => found?.NextAvailableAt is { } next && next >= windowTo,
            found => found is null ? "not in the search" : $"nextAvailableAt={found.NextAvailableAt:O}");
        moved!.NextAvailableAt!.Value.ShouldBe(first.AddDays(7));
        (await FindAsync($"q={lastName}&availableBefore={Uri.EscapeDataString(windowTo.UtcDateTime.ToString("O"))}", professionalId)).ShouldBeNull();

        // 5. Levée du blocage : les créneaux reviennent et la prochaine disponibilité aussi.
        (await SendAsync(token, HttpMethod.Delete, $"/api/v1/slots/block/{blockId}", establishment: establishmentId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SlotsAsync(professionalId, actId, windowFrom, windowTo)).Count.ShouldBe(8);
        await SeedWait.UntilAsync(
            "the next availability comes back after the unblock",
            async () => await FindAsync($"q={lastName}", professionalId),
            found => found?.NextAvailableAt == first,
            found => found is null ? "not in the search" : $"nextAvailableAt={found.NextAvailableAt:O}");
    }

    // ---- Praticien publié -------------------------------------------------------------------------------------------------------------------------

    private async Task<(string Token, Guid ProfessionalId, Guid EstablishmentId, Guid SiteId, string LastName)> PublishPractitionerAsync()
    {
        // Nom unique, lettres seulement : la recherche textuelle le retrouve sans ambiguïté.
        var lastName = "Plages" + new string(Guid.NewGuid().ToString("N")[..8].Select(c => (char)(c <= '9' ? 'k' + (c - '0') : 'a' + (c - 'a'))).ToArray());
        var email = $"dr.agenda.{Guid.NewGuid():N}@e2e.seneya.local";
        await CreateKeycloakUserAsync(email, lastName);
        var token = await _fixture.RequestProfessionalTokenAsync(email, Password);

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
        return (token, professionalId, establishmentId, siteId, lastName);
    }

    // ---- Lectures publiques -----------------------------------------------------------------------------------------------------------------------

    private sealed record SlotRow(DateTimeOffset Start, DateTimeOffset End);

    private sealed record SearchItem(string Kind, Guid Id, DateTimeOffset? NextAvailableAt);

    private async Task<List<SlotRow>> SlotsAsync(Guid professionalId, Guid actId, DateTimeOffset from, DateTimeOffset to)
    {
        var response = await GetAnonymousAsync(
            $"/api/v1/slots?professionalId={professionalId}&actId={actId}&from={Uri.EscapeDataString(from.UtcDateTime.ToString("O"))}&to={Uri.EscapeDataString(to.UtcDateTime.ToString("O"))}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await ReadAsync(response)).EnumerateArray().Select(s => new SlotRow(s.GetProperty("start").GetDateTimeOffset(), s.GetProperty("end").GetDateTimeOffset())).ToList();
    }

    private async Task<List<SearchItem>> SearchAsync(string query)
    {
        var response = await GetAnonymousAsync($"/api/v1/directory/search?{query}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await ReadAsync(response)).GetProperty("items").EnumerateArray()
            .Select(i => new SearchItem(
                i.GetProperty("kind").GetString()!,
                i.GetProperty("id").GetGuid(),
                i.TryGetProperty("nextAvailableAt", out var next) && next.ValueKind == JsonValueKind.String ? next.GetDateTimeOffset() : null))
            .ToList();
    }

    private async Task<SearchItem?> FindAsync(string query, Guid professionalId) =>
        (await SearchAsync(query)).FirstOrDefault(i => i.Kind == "professional" && i.Id == professionalId);

    /// <summary>GET anonyme par la Gateway ; la limitation de débit (429) est attendue puis la requête reprise.</summary>
    private async Task<HttpResponseMessage> GetAnonymousAsync(string path)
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

    // ---- HTTP, attentes, comptes ------------------------------------------------------------------------------------------------------------------

    private async Task<HttpResponseMessage> SendAsync(string token, HttpMethod method, string path, object? body = null, bool idempotent = false, Guid? establishment = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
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
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        if (establishment is not null)
            request.Headers.TryAddWithoutValidation(EstablishmentHeader, establishment.ToString());
        return await _fixture.HttpClient.SendAsync(request);
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) => JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync());

    /// <summary>Sondage borné (90 s, <see cref="SeedWait"/>) d'un traitement asynchrone par événement.</summary>
    private static Task EventuallyAsync(string what, Func<Task<bool>> probe) =>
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
