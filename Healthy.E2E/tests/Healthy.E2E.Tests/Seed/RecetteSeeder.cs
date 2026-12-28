using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Shouldly;

namespace Healthy.E2E.Tests.Seed;

/// <summary>
/// Crée le jeu de données de recette (D13, <see cref="RecetteDataSet"/>) <b>par l'API</b> de la Gateway : comptes Keycloak, profils, justificatifs, vérifications,
/// établissements, sites, appartenances (invitations lues dans Mailpit), actes, suspension, catalogue CMU. Chaque étape lit l'état avant d'écrire : une relance
/// ne crée aucun doublon (idempotence). Ne s'exécute que par les tests de la catégorie <c>Seed</c>.
/// </summary>
public sealed partial class RecetteSeeder
{
    private const string EstablishmentHeader = "X-Establishment-Id";
    private static readonly byte[] Pdf = "%PDF-1.7\n1 0 obj\n<<>>\nendobj\n"u8.ToArray();
    private static readonly TimeSpan EventualTimeout = TimeSpan.FromSeconds(90);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly GatewayE2EFixture _fixture;
    private readonly Dictionary<int, Guid> _professionalIds = [];
    private readonly Dictionary<int, Guid> _establishmentIds = [];

    /// <summary>Crée un générateur contre la Gateway de <paramref name="fixture"/>.</summary>
    public RecetteSeeder(GatewayE2EFixture fixture) => _fixture = fixture;

    /// <summary>Identifiants des praticiens (rang vers identifiant), connus après <see cref="RunAsync"/>.</summary>
    public IReadOnlyDictionary<int, Guid> ProfessionalIds => _professionalIds;

    /// <summary>Identifiants des établissements (rang vers identifiant), connus après <see cref="RunAsync"/>.</summary>
    public IReadOnlyDictionary<int, Guid> EstablishmentIds => _establishmentIds;

    private static string Setting(string name, string defaultValue) => Environment.GetEnvironmentVariable($"E2E__{name}") ?? defaultValue;

    private static string KeycloakBase => Setting("KeycloakBaseUrl", "http://localhost:8080").TrimEnd('/');

    private static string MailpitBase => Setting("MailpitBaseUrl", "http://localhost:8025").TrimEnd('/');

    private static string ProPassword => Setting("SeedProPassword", "seed-pro-password-1");

    /// <summary>Exécute le jeu complet, dans l'ordre : praticiens, établissements, appartenances, actes, suspension, actes supplémentaires, comptes de l'établissement, plages et blocage (itération 15), catalogue CMU.</summary>
    public async Task RunAsync()
    {
        // Avant toute connexion et toute écriture : arrêt clair si un compte du jeu a enregistré un second facteur (D19).
        await SeedSecondFactor.EnsureNoneAsync(
            RecetteDataSet.Professionals.Select(p => p.Email)
                .Append(BookingDataSet.UnpublishedProfessional.Email)
                .Append($"{Setting("SeedVerifierUsername", "platform-verifier")}@healthy.local")
                .Append($"{Setting("SeedAdminUsername", "platform-admin")}@healthy.local"),
            HttpAccountGateway.CredentialTypesAsync);

        var verifier = await _fixture.RequestProfessionalTokenAsync(Setting("SeedVerifierUsername", "platform-verifier"), Setting("SeedVerifierPassword", "pro-dev-password"));
        var platformAdmin = await _fixture.RequestProfessionalTokenAsync(Setting("SeedAdminUsername", "platform-admin"), Setting("SeedAdminPassword", "pro-dev-password"));

        var accounts = new SeedAccountResolver(new HttpAccountGateway(this, platformAdmin));
        foreach (var professional in RecetteDataSet.Professionals)
            await EnsureVerifiedProfessionalAsync(professional, verifier, accounts);

        foreach (var establishment in RecetteDataSet.Establishments)
            await EnsureEstablishmentAsync(establishment, verifier);

        foreach (var practice in RecetteDataSet.Practices)
            await EnsurePracticeAsync(practice);

        await EnsureSuspendedAsync(RecetteDataSet.SuspendedProfessionalIndex, platformAdmin);
        await EnsureExtraActsAsync();
        await EnsureStaffAccountsAsync();
        await EnsureAvailabilityAsync();
        await EnsureCoverageCatalogAsync(platformAdmin);
    }

    // ---- Praticiens -------------------------------------------------------------------------------------------------------------------------------

    private async Task EnsureVerifiedProfessionalAsync(SeedProfessional professional, string verifier, SeedAccountResolver accounts)
    {
        // Staff (API) décide d'abord : un profil existant n'est jamais recréé, et un compte Keycloak manquant arrête le jeu avec un message clair.
        await accounts.EnsureAsync(professional);
        var token = await _fixture.RequestProfessionalTokenAsync(professional.Email, ProPassword);

        var me = await SendAsync(token, HttpMethod.Get, "/api/v1/professionals/me");
        if (me.StatusCode == HttpStatusCode.NotFound)
        {
            me = await SendAsync(token, HttpMethod.Put, "/api/v1/professionals/me", new
            {
                firstName = professional.FirstName,
                lastName = professional.LastName,
                gender = professional.Gender,
                profession = "medecin",
                specialtyCodes = new[] { professional.Specialty },
                orderNumber = professional.OrderNumber,
                bio = "Profil fictif du jeu de recette Seneya."
            });
        }

        me.StatusCode.ShouldBe(HttpStatusCode.OK, await me.Content.ReadAsStringAsync());
        var profile = await ReadAsync(me);
        var id = profile.GetProperty("id").GetGuid();
        _professionalIds[professional.Index] = id;
        var status = profile.GetProperty("verificationStatus").GetString();
        if (status is "verified" or "suspended")
            return;

        if (status == "draft")
        {
            var present = profile.TryGetProperty("documents", out var documents)
                ? documents.EnumerateArray().Select(d => d.GetProperty("kind").GetString()).ToHashSet()
                : [];
            token = await RefreshUntilAsync(professional.Email, claims => claims.TryGetProperty("professional_id", out var claim) && claim.GetString() == id.ToString(), "professional_id");
            foreach (var kind in new[] { "diploma", "identity", "order_registration" }.Where(kind => !present.Contains(kind)))
                (await UploadAsync(token, null, kind, id)).StatusCode.ShouldBe(HttpStatusCode.Created);

            await EventuallyAsync($"submission of professional {professional.Index}", async () => (await SendAsync(token, HttpMethod.Post, "/api/v1/professionals/me/submit")).StatusCode == HttpStatusCode.OK);
        }

        await EventuallyAsync($"verification of professional {professional.Index}", async () =>
            (await SendAsync(verifier, HttpMethod.Post, $"/api/v1/professionals/{id}/verify")).StatusCode == HttpStatusCode.OK);
    }

    /// <summary>Accès réel aux comptes : recherche d'administration de Staff par la Gateway et administration Keycloak (client <c>healthy-staff-admin</c>).</summary>
    private sealed class HttpAccountGateway(RecetteSeeder seeder, string platformAdmin) : ISeedAccountGateway
    {
        public async Task<IReadOnlyList<ExistingProfessional>> FindProfessionalsByEmailAsync(string email)
        {
            var response = await seeder.SendAsync(platformAdmin, HttpMethod.Get, $"/api/v1/admin/professionals?q={Uri.EscapeDataString(email)}");
            response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            return (await ReadAsync(response)).EnumerateArray()
                .Where(p => string.Equals(p.GetProperty("email").GetString(), email, StringComparison.OrdinalIgnoreCase))
                .Select(p => new ExistingProfessional(p.GetProperty("id").GetGuid(), email))
                .ToList();
        }

        public async Task<bool> KeycloakUserExistsAsync(string email)
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{KeycloakBase}/admin/realms/professionals/users?email={Uri.EscapeDataString(email)}&exact=true");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await StaffAdminTokenAsync(client));
            using var response = await client.SendAsync(request);
            response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            return (await ReadAsync(response)).GetArrayLength() > 0;
        }

        /// <summary>Types d'identifiants Keycloak du compte ; vide si le compte n'existe pas encore.</summary>
        public static async Task<IReadOnlyList<string>> CredentialTypesAsync(string email)
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            var token = await StaffAdminTokenAsync(client);
            var users = await GetAdminAsync(client, token, $"users?email={Uri.EscapeDataString(email)}&exact=true");
            var types = new List<string>();
            foreach (var user in users.EnumerateArray())
                types.AddRange((await GetAdminAsync(client, token, $"users/{user.GetProperty("id").GetString()}/credentials")).EnumerateArray().Select(c => c.GetProperty("type").GetString()!));
            return types;
        }

        private static async Task<JsonElement> GetAdminAsync(HttpClient client, string token, string path)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{KeycloakBase}/admin/realms/professionals/{path}");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await client.SendAsync(request);
            response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            return await ReadAsync(response);
        }

        public async Task CreateKeycloakUserAsync(SeedProfessional professional)
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{KeycloakBase}/admin/realms/professionals/users")
            {
                Content = new StringContent(JsonSerializer.Serialize(new
                {
                    username = professional.Email,
                    email = professional.Email,
                    firstName = professional.FirstName,
                    lastName = professional.LastName,
                    enabled = true,
                    emailVerified = true,
                    credentials = new[] { new { type = "password", value = ProPassword, temporary = false } }
                }), Encoding.UTF8, "application/json")
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await StaffAdminTokenAsync(client));
            using var response = await client.SendAsync(request);
            if (response.StatusCode != HttpStatusCode.Conflict)
                response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        }

        internal static async Task<string> StaffAdminTokenAsync(HttpClient client)
        {
            using var tokenResponse = await client.PostAsync($"{KeycloakBase}/realms/professionals/protocol/openid-connect/token", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = "healthy-staff-admin",
                ["client_secret"] = Setting("StaffAdminSecret", "healthy-staff-admin-dev-secret")
            }));
            tokenResponse.StatusCode.ShouldBe(HttpStatusCode.OK, "the healthy-staff-admin client must authenticate");
            return (await ReadAsync(tokenResponse)).GetProperty("access_token").GetString()!;
        }
    }

    // ---- Établissements ---------------------------------------------------------------------------------------------------------------------------

    private async Task EnsureEstablishmentAsync(SeedEstablishment establishment, string verifier)
    {
        var admin = RecetteDataSet.Professionals.Single(p => p.Index == establishment.AdminIndex);
        var token = await _fixture.RequestProfessionalTokenAsync(admin.Email, ProPassword);

        var mine = await ListMineAsync(token);
        var existing = mine.FirstOrDefault(e => e.GetProperty("name").GetString() == establishment.Name);
        Guid id;
        if (existing.ValueKind == JsonValueKind.Undefined)
        {
            var created = await SendAsync(token, HttpMethod.Post, "/api/v1/establishments",
                new { name = establishment.Name, kind = establishment.Kind, legalId = establishment.LegalId, phone = establishment.Phone }, idempotent: true);
            created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
            id = (await ReadAsync(created)).GetProperty("id").GetGuid();
        }
        else
        {
            id = existing.GetProperty("id").GetGuid();
        }

        _establishmentIds[establishment.Index] = id;
        token = await RefreshUntilAsync(admin.Email, claims => HasAdminRole(claims, id), "establishments");

        // Hors cabinet, le créateur n'est qu'administrateur : il reçoit aussi le rôle de praticien (RG-011, il est vérifié) sans quoi l'établissement ne se publie pas (RG-013).
        if (establishment.Kind != "practice")
        {
            var members = (await ReadAsync(await SendAsync(token, HttpMethod.Get, "/api/v1/memberships", establishment: id))).EnumerateArray().ToList();
            var own = members.Single(m => m.TryGetProperty("professionalId", out var owner) && owner.GetGuid() == _professionalIds[admin.Index]);
            if (!own.GetProperty("roles").EnumerateArray().Any(role => role.GetString() == "practitioner"))
            {
                var updated = await SendAsync(token, HttpMethod.Put, $"/api/v1/memberships/{own.GetProperty("id").GetGuid()}", new { roles = new[] { "establishment_admin", "practitioner" } }, establishment: id);
                updated.StatusCode.ShouldBe(HttpStatusCode.OK, await updated.Content.ReadAsStringAsync());
            }
        }

        var status = (await ReadAsync(await SendAsync(token, HttpMethod.Get, $"/api/v1/establishments/{id}", establishment: id))).GetProperty("status").GetString();
        if (status == "draft")
        {
            var sites = await ReadAsync(await SendAsync(token, HttpMethod.Get, $"/api/v1/establishments/{id}/sites", establishment: id));
            if (sites.GetArrayLength() == 0)
            {
                var site = await SendAsync(token, HttpMethod.Post, $"/api/v1/establishments/{id}/sites", new
                {
                    name = "Site principal",
                    communeCode = establishment.Commune,
                    neighbourhoodCode = establishment.Neighbourhood,
                    addressLine = "Adresse fictive du jeu de recette",
                    landmark = establishment.Landmark,
                    location = new { latitude = establishment.Latitude, longitude = establishment.Longitude },
                    openingHours = new
                    {
                        monday = new[] { "08:00-17:00" },
                        tuesday = new[] { "08:00-17:00" },
                        wednesday = new[] { "08:00-17:00" },
                        thursday = new[] { "08:00-17:00" },
                        friday = new[] { "08:00-17:00" }
                    }
                }, idempotent: true, establishment: id);
                site.StatusCode.ShouldBe(HttpStatusCode.Created, await site.Content.ReadAsStringAsync());
            }

            var documents = await ReadAsync(await SendAsync(verifier, HttpMethod.Get, $"/api/v1/documents?subjectId={id}"));
            if (documents.GetArrayLength() == 0)
                (await UploadAsync(token, id, "establishment_authorisation", id)).StatusCode.ShouldBe(HttpStatusCode.Created);

            await EventuallyAsync($"submission of establishment {establishment.Index}", async () =>
                (await SendAsync(token, HttpMethod.Post, $"/api/v1/establishments/{id}/submit", establishment: id)).StatusCode == HttpStatusCode.OK);
            status = "pending_verification";
        }

        if (status == "pending_verification")
        {
            await EventuallyAsync($"verification of establishment {establishment.Index}", async () =>
                (await SendAsync(verifier, HttpMethod.Post, $"/api/v1/establishments/{id}/verify")).StatusCode == HttpStatusCode.OK);
        }

        await EventuallyAsync($"publication of establishment {establishment.Index}", async () =>
        {
            var current = await ReadAsync(await SendAsync(token, HttpMethod.Get, $"/api/v1/establishments/{id}", establishment: id));
            return current.GetProperty("status").GetString() == "published";
        });
    }

    private async Task<List<JsonElement>> ListMineAsync(string token)
    {
        var response = await SendAsync(token, HttpMethod.Get, "/api/v1/establishments/mine");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await ReadAsync(response)).EnumerateArray().ToList();
    }

    // ---- Appartenances et actes -------------------------------------------------------------------------------------------------------------------

    private async Task EnsurePracticeAsync(SeedPractice practice)
    {
        var establishment = RecetteDataSet.Establishments.Single(e => e.Index == practice.EstablishmentIndex);
        var professional = RecetteDataSet.Professionals.Single(p => p.Index == practice.ProfessionalIndex);
        var establishmentId = _establishmentIds[establishment.Index];
        var professionalId = _professionalIds[professional.Index];
        var adminToken = await _fixture.RequestProfessionalTokenAsync(RecetteDataSet.Professionals.Single(p => p.Index == establishment.AdminIndex).Email, ProPassword);

        if (professional.Index != establishment.AdminIndex)
        {
            var members = (await ReadAsync(await SendAsync(adminToken, HttpMethod.Get, "/api/v1/memberships", establishment: establishmentId))).EnumerateArray().ToList();
            var membership = members.FirstOrDefault(m =>
                string.Equals(m.GetProperty("professionalEmail").GetString(), professional.Email, StringComparison.OrdinalIgnoreCase)
                && m.GetProperty("status").GetString() is "active" or "invited");
            if (membership.ValueKind == JsonValueKind.Undefined)
            {
                var invited = await SendAsync(adminToken, HttpMethod.Post, "/api/v1/memberships",
                    new { professionalEmail = professional.Email, roles = new[] { "practitioner" } }, idempotent: true, establishment: establishmentId);
                invited.StatusCode.ShouldBe(HttpStatusCode.Created, await invited.Content.ReadAsStringAsync());
                membership = await ReadAsync(invited);
            }

            if (membership.GetProperty("status").GetString() == "invited")
            {
                var invitationToken = string.Empty;
                await EventuallyAsync($"invitation e-mail of professional {professional.Index}", async () =>
                {
                    invitationToken = await ReadInvitationTokenAsync(professional.Email, establishmentId) ?? string.Empty;
                    return invitationToken.Length > 0;
                });
                var invitee = await _fixture.RequestProfessionalTokenAsync(professional.Email, ProPassword);
                var accepted = await SendAsync(invitee, HttpMethod.Post, $"/api/v1/invitations/{invitationToken}/accept", idempotent: true);
                accepted.StatusCode.ShouldBe(HttpStatusCode.OK, await accepted.Content.ReadAsStringAsync());
            }
        }

        var acts = (await ReadAsync(await SendAsync(adminToken, HttpMethod.Get, "/api/v1/acts", establishment: establishmentId))).EnumerateArray().ToList();
        if (acts.Any(a => a.GetProperty("professionalId").GetGuid() == professionalId && a.GetProperty("label").GetString() == practice.ActLabel))
            return;

        var act = await SendAsync(adminToken, HttpMethod.Post, "/api/v1/acts",
            new { professionalId, label = practice.ActLabel, durationMinutes = 30, feeXof = practice.FeeXof, depositXof = practice.DepositXof, cmuCovered = practice.CmuCovered, onlineBooking = true },
            idempotent: true, establishment: establishmentId);
        act.StatusCode.ShouldBe(HttpStatusCode.Created, await act.Content.ReadAsStringAsync());
    }

    // ---- Suspension et catalogue CMU --------------------------------------------------------------------------------------------------------------

    private async Task EnsureSuspendedAsync(int index, string platformAdmin)
    {
        var professional = RecetteDataSet.Professionals.Single(p => p.Index == index);
        var token = await _fixture.RequestProfessionalTokenAsync(professional.Email, ProPassword);
        var profile = await ReadAsync(await SendAsync(token, HttpMethod.Get, "/api/v1/professionals/me"));
        if (profile.GetProperty("verificationStatus").GetString() == "suspended")
            return;

        var suspended = await SendAsync(platformAdmin, HttpMethod.Post, $"/api/v1/professionals/{_professionalIds[index]}/suspend", new { reason = "Jeu de recette : praticien suspendu (fictif)" });
        suspended.StatusCode.ShouldBe(HttpStatusCode.OK, await suspended.Content.ReadAsStringAsync());
    }

    private async Task EnsureCoverageCatalogAsync(string platformAdmin)
    {
        var conventioned = RecetteDataSet.Establishments.Where(e => e.Conventioned).Select(e => _establishmentIds[e.Index]).Order().ToList();
        var template = JsonSerializer.Deserialize<JsonElement>(await File.ReadAllTextAsync(CatalogFilePath()));

        var current = await _fixture.SendAsync(HttpMethod.Get, "/api/v1/coverage/catalog", authenticated: false);
        if (current.StatusCode == HttpStatusCode.OK)
        {
            var catalog = await ReadAsync(current);
            var ids = catalog.GetProperty("conventionedEstablishmentIds").EnumerateArray().Select(i => i.GetGuid()).Order().ToList();
            if (catalog.GetProperty("source").GetString() == template.GetProperty("source").GetString() && ids.SequenceEqual(conventioned))
                return;
        }

        var body = new
        {
            source = template.GetProperty("source").GetString(),
            referenceDate = template.GetProperty("referenceDate").GetString(),
            coveredServices = template.GetProperty("coveredServices"),
            conventionedEstablishmentIds = conventioned
        };
        var imported = await SendAsync(platformAdmin, HttpMethod.Put, "/api/v1/admin/coverage/catalog", body, idempotent: true);
        imported.StatusCode.ShouldBe(HttpStatusCode.OK, await imported.Content.ReadAsStringAsync());
    }

    /// <summary>Chemin du catalogue CMU fictif de recette : <c>E2E__SeedCatalogPath</c>, sinon remontée depuis le dossier d'exécution jusqu'au dépôt.</summary>
    private static string CatalogFilePath()
    {
        var configured = Environment.GetEnvironmentVariable("E2E__SeedCatalogPath");
        if (!string.IsNullOrWhiteSpace(configured))
            return configured;

        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "docs", "realisation", "recette", "donnees", "catalogue-cmu-recette.json");
            if (File.Exists(candidate))
                return candidate;
        }

        throw new FileNotFoundException("catalogue-cmu-recette.json not found; set E2E__SeedCatalogPath.");
    }

    // ---- Mailpit, HTTP et attentes ----------------------------------------------------------------------------------------------------------------

    /// <summary>Jeton du lien d'invitation lu dans Mailpit ; le jeton commence par l'identifiant de l'établissement (sans tirets), ce qui distingue les invitations d'un même destinataire.</summary>
    private static async Task<string?> ReadInvitationTokenAsync(string address, Guid establishmentId)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        using var search = await client.GetAsync($"{MailpitBase}/api/v1/search?query={Uri.EscapeDataString("to:" + address)}");
        search.StatusCode.ShouldBe(HttpStatusCode.OK);
        foreach (var message in (await ReadAsync(search)).GetProperty("messages").EnumerateArray())
        {
            using var detail = await client.GetAsync($"{MailpitBase}/api/v1/message/{message.GetProperty("ID").GetString()}");
            var text = (await ReadAsync(detail)).GetProperty("Text").GetString() ?? string.Empty;
            var match = InvitationLink().Match(text);
            if (match.Success && match.Groups[1].Value.StartsWith(establishmentId.ToString("N"), StringComparison.OrdinalIgnoreCase))
                return match.Groups[1].Value;
        }

        return null;
    }

    [GeneratedRegex(@"/invitation/([^\s""<>/?#]+)")]
    private static partial Regex InvitationLink();

    private async Task<HttpResponseMessage> SendAsync(string token, HttpMethod method, string path, object? body = null, bool idempotent = false, Guid? establishment = null)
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

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) => JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync());

    private static Task EventuallyAsync(string what, Func<Task<bool>> probe) =>
        SeedWait.UntilAsync(what, probe, reached => reached, _ => "not reached", EventualTimeout);

    private async Task<string> RefreshUntilAsync(string email, Func<JsonElement, bool> expected, string claim)
    {
        var token = string.Empty;
        await EventuallyAsync($"claim '{claim}' in the token of {email}", async () =>
        {
            token = await _fixture.RequestProfessionalTokenAsync(email, ProPassword);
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
}
