using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Shouldly;

namespace Healthy.E2E.Tests.Seed;

/// <summary>
/// Volet « agenda » du jeu de recette (itération 15, D11), toujours <b>par l'API</b> de la Gateway et idempotent : un second acte de 45 minutes, les comptes
/// non praticiens de l'établissement 1 (secrétariat, accueil, administrateur, remplaçant), les plages hebdomadaires de <see cref="RecetteDataSet.Rules"/> et
/// un blocage. Chaque étape lit l'état avant d'écrire.
/// </summary>
public sealed partial class RecetteSeeder
{
    /// <summary>Identifiants des sites (rang de l'établissement vers identifiant du site unique), connus après <see cref="RunAsync"/>.</summary>
    public IReadOnlyDictionary<int, Guid> SiteIds => _siteIds;

    /// <summary>Identifiants des actes (rang du praticien, rang de l'établissement, libellé), connus après <see cref="RunAsync"/>.</summary>
    public IReadOnlyDictionary<(int Professional, int Establishment, string Label), Guid> ActIds => _actIds;

    /// <summary>Début du blocage du jeu (praticien <see cref="RecetteDataSet.BlockedProfessionalIndex"/>), connu après <see cref="RunAsync"/>.</summary>
    public DateTimeOffset? BlockFrom { get; private set; }

    private readonly Dictionary<int, Guid> _siteIds = [];
    private readonly Dictionary<(int Professional, int Establishment, string Label), Guid> _actIds = [];

    private async Task<string> AdminTokenAsync(int establishmentIndex) =>
        await _fixture.RequestProfessionalTokenAsync(
            RecetteDataSet.Professionals.Single(p => p.Index == RecetteDataSet.Establishments.Single(e => e.Index == establishmentIndex).AdminIndex).Email, ProPassword);

    // ---- Actes supplémentaires --------------------------------------------------------------------------------------------------------------------

    private async Task EnsureExtraActsAsync()
    {
        foreach (var extra in RecetteDataSet.ExtraActs)
        {
            var establishmentId = _establishmentIds[extra.EstablishmentIndex];
            var professionalId = _professionalIds[extra.ProfessionalIndex];
            var adminToken = await AdminTokenAsync(extra.EstablishmentIndex);
            var acts = await ListActsAsync(adminToken, establishmentId);
            if (acts.Any(a => a.GetProperty("professionalId").GetGuid() == professionalId && a.GetProperty("label").GetString() == extra.Label))
                continue;

            var created = await SendAsync(adminToken, HttpMethod.Post, "/api/v1/acts",
                new { professionalId, label = extra.Label, durationMinutes = extra.DurationMinutes, feeXof = extra.FeeXof, depositXof = 0, cmuCovered = false, onlineBooking = true },
                idempotent: true, establishment: establishmentId);
            created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        }
    }

    private async Task<List<JsonElement>> ListActsAsync(string token, Guid establishmentId)
    {
        var response = await SendAsync(token, HttpMethod.Get, "/api/v1/acts", establishment: establishmentId);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await ReadAsync(response)).EnumerateArray().ToList();
    }

    // ---- Comptes non praticiens -------------------------------------------------------------------------------------------------------------------

    private async Task EnsureStaffAccountsAsync()
    {
        foreach (var account in RecetteDataSet.StaffAccounts)
            await EnsureStaffAccountAsync(account);
    }

    /// <summary>Compte non praticien de l'établissement 1 : créé, invité puis accepté au premier passage ; le compte n'est plus connecté ensuite.</summary>
    private async Task EnsureStaffAccountAsync(SeedStaffAccount account)
    {
        const int establishmentIndex = 1;
        var establishmentId = _establishmentIds[establishmentIndex];
        var adminToken = await AdminTokenAsync(establishmentIndex);
        // Le compte Keycloak d'abord (un compte déjà présent est conservé), puis l'appartenance : invitation lue dans Mailpit puis acceptée par le compte.
        await EnsureKeycloakStaffUserAsync(account);

        var members = (await ReadAsync(await SendAsync(adminToken, HttpMethod.Get, "/api/v1/memberships", establishment: establishmentId))).EnumerateArray().ToList();
        var membership = members.FirstOrDefault(m =>
            string.Equals(m.GetProperty("professionalEmail").GetString(), account.Email, StringComparison.OrdinalIgnoreCase)
            && m.GetProperty("status").GetString() is "active" or "invited");
        if (membership.ValueKind == JsonValueKind.Undefined)
        {
            var invited = await SendAsync(adminToken, HttpMethod.Post, "/api/v1/memberships",
                new { professionalEmail = account.Email, roles = new[] { account.Role } }, idempotent: true, establishment: establishmentId);
            invited.StatusCode.ShouldBe(HttpStatusCode.Created, await invited.Content.ReadAsStringAsync());
            membership = await ReadAsync(invited);
        }

        if (membership.GetProperty("status").GetString() != "invited")
            return;

        var invitationToken = string.Empty;
        await EventuallyAsync($"invitation e-mail of the account '{account.Key}'", async () =>
        {
            invitationToken = await ReadInvitationTokenAsync(account.Email, establishmentId) ?? string.Empty;
            return invitationToken.Length > 0;
        });
        var invitee = await _fixture.RequestProfessionalTokenAsync(account.Email, ProPassword);
        var accepted = await SendAsync(invitee, HttpMethod.Post, $"/api/v1/invitations/{invitationToken}/accept", idempotent: true);
        accepted.StatusCode.ShouldBe(HttpStatusCode.OK, await accepted.Content.ReadAsStringAsync());
    }

    private static async Task EnsureKeycloakStaffUserAsync(SeedStaffAccount account)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        var adminToken = await HttpAccountGateway.StaffAdminTokenAsync(client);

        using (var lookup = new HttpRequestMessage(HttpMethod.Get, $"{KeycloakBase}/admin/realms/professionals/users?email={Uri.EscapeDataString(account.Email)}&exact=true"))
        {
            lookup.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", adminToken);
            using var found = await client.SendAsync(lookup);
            found.StatusCode.ShouldBe(HttpStatusCode.OK, await found.Content.ReadAsStringAsync());
            if ((await ReadAsync(found)).GetArrayLength() > 0)
                return;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{KeycloakBase}/admin/realms/professionals/users")
        {
            Content = new StringContent(JsonSerializer.Serialize(new
            {
                username = account.Email,
                email = account.Email,
                firstName = account.FirstName,
                lastName = account.LastName,
                enabled = true,
                emailVerified = true,
                credentials = new[] { new { type = "password", value = ProPassword, temporary = false } }
            }), Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", adminToken);
        using var response = await client.SendAsync(request);
        if (response.StatusCode != HttpStatusCode.Conflict)
            response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
    }

    // ---- Plages et blocage ------------------------------------------------------------------------------------------------------------------------

    private async Task EnsureAvailabilityAsync()
    {
        foreach (var establishment in RecetteDataSet.Establishments)
        {
            var establishmentId = _establishmentIds[establishment.Index];
            var adminToken = await AdminTokenAsync(establishment.Index);
            var sites = (await ReadAsync(await SendAsync(adminToken, HttpMethod.Get, $"/api/v1/establishments/{establishmentId}/sites", establishment: establishmentId))).EnumerateArray().ToList();
            sites.Count.ShouldBeGreaterThan(0);
            _siteIds[establishment.Index] = sites[0].GetProperty("id").GetGuid();
            foreach (var act in await ListActsAsync(adminToken, establishmentId))
            {
                var owner = _professionalIds.FirstOrDefault(p => p.Value == act.GetProperty("professionalId").GetGuid());
                if (owner.Key != 0)
                    _actIds[(owner.Key, establishment.Index, act.GetProperty("label").GetString()!)] = act.GetProperty("id").GetGuid();
            }
        }

        foreach (var rule in RecetteDataSet.Rules)
            await EnsureRuleAsync(rule);

        await EnsureBlockAsync();
    }

    /// <summary>Jeton du praticien dont le claim <c>establishments</c> porte l'établissement (la synchronisation de Staff est asynchrone).</summary>
    private Task<string> PractitionerTokenAsync(int professionalIndex, Guid establishmentId) =>
        RefreshUntilAsync(RecetteDataSet.Professionals.Single(p => p.Index == professionalIndex).Email, claims => HasEstablishment(claims, establishmentId), "establishments");

    private static bool HasEstablishment(JsonElement claims, Guid establishmentId)
    {
        if (!claims.TryGetProperty("establishments", out var value))
            return false;
        var list = value.ValueKind == JsonValueKind.String ? JsonSerializer.Deserialize<JsonElement>(value.GetString()!) : value;
        return list.EnumerateArray().Any(entry => entry.GetProperty("id").GetString() == establishmentId.ToString());
    }

    private async Task EnsureRuleAsync(SeedRule rule)
    {
        var establishmentId = _establishmentIds[rule.EstablishmentIndex];
        var professionalId = _professionalIds[rule.ProfessionalIndex];
        var siteId = _siteIds[rule.EstablishmentIndex];
        var token = await PractitionerTokenAsync(rule.ProfessionalIndex, establishmentId);

        var listed = await ProjectedAsync($"rules of professional {rule.ProfessionalIndex}",
            () => SendAsync(token, HttpMethod.Get, $"/api/v1/availability-rules?professionalId={professionalId}&siteId={siteId}", establishment: establishmentId));
        listed.StatusCode.ShouldBe(HttpStatusCode.OK, await listed.Content.ReadAsStringAsync());
        var exists = (await ReadAsync(listed)).EnumerateArray().Any(r =>
            r.GetProperty("weekday").GetInt32() == rule.Weekday
            && r.GetProperty("startTime").GetString()!.StartsWith(rule.StartTime, StringComparison.Ordinal)
            && r.GetProperty("endTime").GetString()!.StartsWith(rule.EndTime, StringComparison.Ordinal));
        if (exists)
            return;

        var actIds = rule.ActLabels.Select(label => _actIds[(rule.ProfessionalIndex, rule.EstablishmentIndex, label)]).ToArray();
        var created = await ProjectedAsync($"creation of a rule of professional {rule.ProfessionalIndex}", () => SendAsync(token, HttpMethod.Post, "/api/v1/availability-rules",
            new { professionalId, siteId, weekday = rule.Weekday, startTime = rule.StartTime, endTime = rule.EndTime, actIds, onlineBooking = rule.OnlineBooking },
            idempotent: true, establishment: establishmentId));
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
    }

    private async Task EnsureBlockAsync()
    {
        var index = RecetteDataSet.BlockedProfessionalIndex;
        var establishmentId = _establishmentIds[1];
        var professionalId = _professionalIds[index];
        var token = await PractitionerTokenAsync(index, establishmentId);

        // Le blocage existe déjà s'il porte le motif du jeu dans les 42 jours à venir (fenêtre maximale de getAgenda).
        var today = DateTime.UtcNow.Date;
        var agenda = await ProjectedAsync("agenda of the blocked professional", () => SendAsync(token, HttpMethod.Get,
            $"/api/v1/agenda?from={today:yyyy-MM-dd}T00:00:00Z&to={today.AddDays(41):yyyy-MM-dd}T00:00:00Z&professionalIds={professionalId}", establishment: establishmentId));
        agenda.StatusCode.ShouldBe(HttpStatusCode.OK, await agenda.Content.ReadAsStringAsync());
        var existing = (await ReadAsync(agenda)).GetProperty("blocks").EnumerateArray()
            .Where(b => b.TryGetProperty("reason", out var reason) && reason.GetString() == RecetteDataSet.BlockReason).ToList();
        if (existing.Count > 0)
        {
            BlockFrom = existing[0].GetProperty("from").GetDateTimeOffset();
            return;
        }

        // Premier mercredi au moins 14 jours après l'exécution, de 10:00 à 11:00 (Africa/Abidjan est à UTC+0, sans changement d'heure).
        var day = today.AddDays(14);
        while (day.DayOfWeek != DayOfWeek.Wednesday)
            day = day.AddDays(1);
        var created = await ProjectedAsync("block of the blocked professional", () => SendAsync(token, HttpMethod.Post, "/api/v1/slots/block",
            new { professionalId, from = BlockInstant(day, 10), to = BlockInstant(day, 11), reason = RecetteDataSet.BlockReason }, idempotent: true, establishment: establishmentId));
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        BlockFrom = (await ReadAsync(created)).GetProperty("from").GetDateTimeOffset();
    }

    /// <summary>
    /// Appointment tient ses propres projections (acte, appartenance, site : événements asynchrones). Tant qu'elles ne sont pas arrivées, la route répond
    /// <c>400</c> ou <c>404</c> : l'appel est repris, dans un délai borné, jusqu'à une autre réponse (renvoyée telle quelle, succès ou refus définitif).
    /// </summary>
    private static Task<HttpResponseMessage> ProjectedAsync(string what, Func<Task<HttpResponseMessage>> send) =>
        SeedWait.UntilAsync(
            $"Appointment projections ready for the {what}",
            send,
            response => response.StatusCode is not (HttpStatusCode.BadRequest or HttpStatusCode.NotFound),
            response => $"{(int)response.StatusCode}",
            EventualTimeout);

    private static string BlockInstant(DateTime day, int hour) => day.AddHours(hour).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
}
