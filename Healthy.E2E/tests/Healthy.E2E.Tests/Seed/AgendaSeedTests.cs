using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests.Seed;

/// <summary>
/// Catégorie <c>Seed</c> (itération 15, D11) : crée le jeu de recette avec son volet agenda (plages, second acte, blocage, comptes de l'établissement 1) puis le
/// contrôle par la Gateway. Ignorés sans <c>E2E__SeedEnabled=true</c> ; relançables sans doublon.
/// </summary>
[Collection(E2ECollection.Name)]
[Trait("Category", "Seed")]
public sealed class AgendaSeedTests
{
    private readonly GatewayE2EFixture _fixture;

    public AgendaSeedTests(GatewayE2EFixture fixture) => _fixture = fixture;

    [SeedFact]
    public async Task Given_TheSeededAgenda_When_ReadingSlotsAndTheDirectory_Then_TheDatasetShowsRulesActsBlockAndNextAvailabilities()
    {
        var seeder = new RecetteSeeder(_fixture);
        await seeder.RunAsync();
        seeder.BlockFrom.ShouldNotBeNull();

        // Praticien 1 : actes de 30 et de 45 minutes sur la même plage du mercredi ; chaque durée donne des créneaux de sa durée.
        var shortAct = seeder.ActIds[(1, 1, "Consultation de pédiatrie")];
        var longAct = seeder.ActIds[(1, 1, "Consultation de pédiatrie longue (45 min)")];
        var from = DateTimeOffset.UtcNow;
        var to = from.AddDays(14);
        var short30 = await SlotsAsync(seeder.ProfessionalIds[1], shortAct, from, to, untilNotEmpty: true);
        var long45 = await SlotsAsync(seeder.ProfessionalIds[1], longAct, from, to, untilNotEmpty: true);
        short30.ShouldNotBeEmpty();
        long45.ShouldNotBeEmpty();
        short30.ShouldAllBe(s => s.End - s.Start == TimeSpan.FromMinutes(30));
        long45.ShouldAllBe(s => s.End - s.Start == TimeSpan.FromMinutes(45));

        // Blocage : le mercredi bloqué, aucun créneau ne recoupe 10:00-11:00 mais la matinée reste réservable.
        var blockDay = seeder.BlockFrom!.Value.UtcDateTime.Date;
        var blocked = await SlotsAsync(seeder.ProfessionalIds[1], shortAct, new DateTimeOffset(blockDay, TimeSpan.Zero), new DateTimeOffset(blockDay.AddDays(1), TimeSpan.Zero), untilNotEmpty: true);
        blocked.ShouldNotBeEmpty();
        blocked.ShouldAllBe(s => s.End <= seeder.BlockFrom.Value || s.Start >= seeder.BlockFrom.Value.AddHours(1));

        // Plage non réservable en ligne (praticien 2) et praticien sans plage (praticien 6) : aucun créneau public.
        (await SlotsAsync(seeder.ProfessionalIds[RecetteDataSet.OfflineOnlyProfessionalIndex], seeder.ActIds[(2, 2, "Consultation de médecine générale")], from, to)).ShouldBeEmpty();
        (await SlotsAsync(seeder.ProfessionalIds[RecetteDataSet.ProfessionalWithoutRulesIndex], seeder.ActIds[(6, 6, "Consultation de médecine générale")], from, to)).ShouldBeEmpty();

        // Praticien 3 sur deux établissements, plages adjacentes du lundi : créneaux sur les deux sites, jamais deux à la même heure (RG-033).
        var siteEstablishment3 = seeder.SiteIds[3];
        var siteEstablishment1 = seeder.SiteIds[1];
        var cardiologyNorth = await SlotsAsync(seeder.ProfessionalIds[3], seeder.ActIds[(3, 3, "Consultation de cardiologie")], from, to, siteEstablishment3, untilNotEmpty: true);
        var cardiologyNiangon = await SlotsAsync(seeder.ProfessionalIds[3], seeder.ActIds[(3, 1, "Consultation de cardiologie")], from, to, siteEstablishment1, untilNotEmpty: true);
        cardiologyNorth.ShouldNotBeEmpty();
        cardiologyNiangon.ShouldNotBeEmpty();
        cardiologyNorth.Select(s => s.Start).Intersect(cardiologyNiangon.Select(s => s.Start)).ShouldBeEmpty();

        // Praticien 7 : sa fiche doit aussi être publiée (D8) avant de lire les prochaines disponibilités, sinon le recalcul qui suit la publication peut encore les déplacer.
        (await SlotsAsync(seeder.ProfessionalIds[7], seeder.ActIds[(7, 2, "Consultation de pédiatrie")], from, to, untilNotEmpty: true)).ShouldNotBeEmpty();

        // Annuaire (projection asynchrone de appointment.slots-changed) : prochaines disponibilités des praticiens 1, 3 et 7, aucune pour les praticiens 2 et 6.
        var withSlots = new[] { 1, 3, 7 }.Select(i => seeder.ProfessionalIds[i]).ToHashSet();
        var withoutSlots = new[] { 2, 6 }.Select(i => seeder.ProfessionalIds[i]).ToHashSet();
        var known = withSlots.Concat(withoutSlots).ToHashSet();
        var entries = await SeedWait.UntilAsync(
            "paediatricians 1 and 7 and cardiologist 3 with a next availability, professionals 2 and 6 without",
            async () => (await SearchAsync("sort=availability&pageSize=100")).Where(i => i.Kind == "professional").ToList(),
            list => withSlots.All(id => list.Any(e => e.Id == id && e.NextAvailableAt is not null))
                && withoutSlots.All(id => list.Any(e => e.Id == id && e.NextAvailableAt is null)),
            list => string.Join(", ", list.Where(e => known.Contains(e.Id)).Select(e => $"{e.Id}={e.NextAvailableAt:O}")));

        // US-020 c2 : tri par disponibilité (dates croissantes, entrées sans disponibilité en dernier) sur l'ensemble de la page.
        var dates = entries.Select(e => e.NextAvailableAt).ToList();
        var firstNull = dates.FindIndex(d => d is null);
        if (firstNull >= 0)
            dates.Skip(firstNull).All(d => d is null).ShouldBeTrue("entries without a next availability come last");
        var dated = dates.Where(d => d is not null).Select(d => d!.Value).ToList();
        dated.ShouldBe(dated.Order().ToList());

        // US-022 c2 : « disponible avant » (strict) ne retient que les entrées dont la prochaine disponibilité est antérieure.
        var earliest = entries.Where(e => withSlots.Contains(e.Id)).Min(e => e.NextAvailableAt!.Value);
        var latest = entries.Where(e => withSlots.Contains(e.Id)).Max(e => e.NextAvailableAt!.Value);
        var beforeAll = (await SearchAsync($"availableBefore={Uri.EscapeDataString(latest.AddMinutes(1).UtcDateTime.ToString("O"))}&pageSize=100")).Where(i => i.Kind == "professional").Select(i => i.Id).ToHashSet();
        withSlots.ShouldBeSubsetOf(beforeAll);
        withoutSlots.Intersect(beforeAll).ShouldBeEmpty();
        var beforeEarliest = (await SearchAsync($"availableBefore={Uri.EscapeDataString(earliest.UtcDateTime.ToString("O"))}&pageSize=100")).Select(i => i.Id).ToHashSet();
        var tooEarly = known.Intersect(beforeEarliest).ToList();
        var fresh = tooEarly.Count == 0 ? [] : (await SearchAsync("sort=availability&pageSize=100")).Where(i => tooEarly.Contains(i.Id)).Select(i => $"{i.Id}={i.NextAvailableAt:O}").ToList();
        tooEarly.ShouldBeEmpty($"earliest={earliest:O}; first reading: {string.Join(", ", entries.Where(e => known.Contains(e.Id)).Select(e => $"{e.Id}={e.NextAvailableAt:O}"))}; fresh reading of the offenders: {string.Join(", ", fresh)}");

        // Fiche du praticien 1 : ses deux actes (30 et 45 minutes) sont publiés.
        var profile = await GetAnonymousAsync($"/api/v1/directory/professionals/{seeder.ProfessionalIds[1]}");
        profile.StatusCode.ShouldBe(HttpStatusCode.OK, await profile.Content.ReadAsStringAsync());
        var durations = JsonSerializer.Deserialize<JsonElement>(await profile.Content.ReadAsStringAsync()).GetProperty("acts").EnumerateArray()
            .Select(a => a.GetProperty("durationMinutes").GetInt32()).ToList();
        durations.ShouldContain(30);
        durations.ShouldContain(45);
    }

    [SeedFact]
    public async Task Given_TheSeededStaffAccounts_When_SigningInAndReadingTheAgenda_Then_TheRolesCanReadButOnlySecretaryAndAdminCanManage()
    {
        var seeder = new RecetteSeeder(_fixture);
        await seeder.RunAsync();

        var establishmentId = seeder.EstablishmentIds[1];
        var professionalId = seeder.ProfessionalIds[1];
        var window = $"from={DateTime.UtcNow:yyyy-MM-dd}T00:00:00Z&to={DateTime.UtcNow.AddDays(13):yyyy-MM-dd}T00:00:00Z&professionalIds={professionalId}";

        foreach (var account in RecetteDataSet.StaffAccounts.Where(a => a.Role != "replacement"))
        {
            // Le claim establishments est posé par la synchronisation de Staff (asynchrone) : jeton relu jusqu'à ce qu'il porte l'établissement et le rôle.
            var token = await SeedWait.UntilAsync(
                $"the token of '{account.Key}' carries the establishment and the role '{account.Role}'",
                () => _fixture.RequestProfessionalTokenAsync(account.Email, Setting("SeedProPassword", "seed-pro-password-1")),
                jwt => HasRole(jwt, establishmentId, account.Role),
                _ => "claim absent");

            var agenda = await SendAsync(token, HttpMethod.Get, $"/api/v1/agenda?{window}", establishmentId);
            agenda.StatusCode.ShouldBe(HttpStatusCode.OK, $"{account.Key}: {await agenda.Content.ReadAsStringAsync()}");
            JsonSerializer.Deserialize<JsonElement>(await agenda.Content.ReadAsStringAsync()).GetProperty("availability").GetArrayLength().ShouldBeGreaterThan(0);

            // Gérer une plage (POL-154) : l'accueil lit sans gérer. Un corps invalide suffit : le refus de droit précède la validation.
            var manage = await SendAsync(token, HttpMethod.Delete, $"/api/v1/availability-rules/{Guid.NewGuid()}", establishmentId);
            if (account.Role == "reception")
                manage.StatusCode.ShouldBe(HttpStatusCode.Forbidden, account.Key);
            else
                manage.StatusCode.ShouldBe(HttpStatusCode.NotFound, $"{account.Key}: {await manage.Content.ReadAsStringAsync()}");
        }
    }

    private static string Setting(string name, string defaultValue) => Environment.GetEnvironmentVariable($"E2E__{name}") ?? defaultValue;

    private static bool HasRole(string jwt, Guid establishmentId, string role)
    {
        var payload = jwt.Split('.')[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + ((4 - (payload.Length % 4)) % 4), '=');
        var claims = JsonSerializer.Deserialize<JsonElement>(Convert.FromBase64String(payload));
        if (!claims.TryGetProperty("establishments", out var value))
            return false;
        var list = value.ValueKind == JsonValueKind.String ? JsonSerializer.Deserialize<JsonElement>(value.GetString()!) : value;
        return list.EnumerateArray().Any(entry =>
            entry.GetProperty("id").GetString() == establishmentId.ToString()
            && entry.GetProperty("roles").EnumerateArray().Any(r => r.GetString() == role));
    }

    private async Task<HttpResponseMessage> SendAsync(string token, HttpMethod method, string path, Guid establishmentId)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await _fixture.Tokens.CurrentAsync(token));
        request.Headers.TryAddWithoutValidation("X-Establishment-Id", establishmentId.ToString());
        return await _fixture.HttpClient.SendAsync(request);
    }

    private sealed record SlotRow(DateTimeOffset Start, DateTimeOffset End);

    private sealed record SearchItem(string Kind, Guid Id, DateTimeOffset? NextAvailableAt);

    /// <summary>
    /// Créneaux publics. Depuis D8, rien n'est servi tant que la fiche n'est pas publiée dans la projection <c>listings</c> d'Appointment
    /// (<c>directory.listing-changed</c>, asynchrone) : avec <paramref name="untilNotEmpty"/>, la lecture est reprise par sondage borné (<see cref="SeedWait"/>).
    /// </summary>
    private async Task<List<SlotRow>> SlotsAsync(Guid professionalId, Guid actId, DateTimeOffset from, DateTimeOffset to, Guid? siteId = null, bool untilNotEmpty = false)
    {
        var query = $"professionalId={professionalId}&actId={actId}&from={Uri.EscapeDataString(from.UtcDateTime.ToString("O"))}&to={Uri.EscapeDataString(to.UtcDateTime.ToString("O"))}"
            + (siteId is null ? string.Empty : $"&siteId={siteId}");

        async Task<List<SlotRow>> ReadOnceAsync()
        {
            var response = await GetAnonymousAsync($"/api/v1/slots?{query}");
            response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            return JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync()).EnumerateArray()
                .Select(s => new SlotRow(s.GetProperty("start").GetDateTimeOffset(), s.GetProperty("end").GetDateTimeOffset())).ToList();
        }

        return untilNotEmpty
            ? await SeedWait.UntilAsync($"the listing of professional {professionalId} is published so the slots are served (D8)", ReadOnceAsync, slots => slots.Count > 0, _ => "no slot served yet")
            : await ReadOnceAsync();
    }

    private async Task<List<SearchItem>> SearchAsync(string query)
    {
        var response = await GetAnonymousAsync($"/api/v1/directory/search?{query}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync()).GetProperty("items").EnumerateArray()
            .Select(i => new SearchItem(
                i.GetProperty("kind").GetString()!,
                i.GetProperty("id").GetGuid(),
                i.TryGetProperty("nextAvailableAt", out var next) && next.ValueKind == JsonValueKind.String ? next.GetDateTimeOffset() : null))
            .ToList();
    }

    /// <summary>GET anonyme par la Gateway ; la limitation de débit des routes anonymes (429) est attendue puis la requête reprise.</summary>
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
}
