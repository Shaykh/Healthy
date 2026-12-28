using System.Net;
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
    private readonly GatewayE2EFixture _fixture;
    private readonly ProfessionalPublisher _publisher;

    public AgendaJourneyE2ETests(GatewayE2EFixture fixture)
    {
        _fixture = fixture;
        _publisher = new ProfessionalPublisher(fixture);
    }

    [Fact]
    public async Task Given_APublishedPractitioner_When_CreatingARuleAndABlock_Then_TheSearchSortsByAvailabilityAndTheSlotsAppearAndDisappear()
    {
        if (_fixture.AuthMode != E2EAuthMode.Keycloak)
            throw new InvalidOperationException("The agenda journey requires E2E:AuthMode=Keycloak.");

        var practitioner = await _publisher.PublishPractitionerAsync();
        var (token, professionalId, establishmentId, siteId, lastName) = (practitioner.Token, practitioner.ProfessionalId, practitioner.EstablishmentId, practitioner.SiteId, practitioner.LastName);

        // Directory : acte et lieu publiés (attente de la projection), identifiant de l'acte lu sur la fiche.
        var actId = await _publisher.WaitForPublishedActAsync(practitioner);

        // Sans plage : aucun créneau, aucune prochaine disponibilité.
        (await SlotsAsync(professionalId, actId, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(3))).ShouldBeEmpty();

        // 1. Plage du lendemain (08:00-12:00, réservable en ligne) ; la même plage est refusée (chevauchement, RG-033).
        var tomorrow = DateTime.UtcNow.Date.AddDays(1);
        var weekday = tomorrow.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)tomorrow.DayOfWeek;
        var rule = new { professionalId, siteId, weekday, startTime = "08:00", endTime = "12:00", actIds = new[] { actId }, onlineBooking = true };
        var created = await _publisher.CreateRuleAsync(practitioner, actId, tomorrow);
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var overlap = await SendAsync(token, HttpMethod.Post, "/api/v1/availability-rules", rule, idempotent: true, establishment: establishmentId);
        overlap.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await overlap.Content.ReadAsStringAsync()).ShouldContain("appointment.availability_overlap");

        // 2. Créneaux publics (calcul à la demande) : huit créneaux de 30 minutes demain de 08:00 à 12:00. Depuis D8, ils ne sont servis qu'une fois la fiche
        // publiée dans la projection listings d'Appointment (directory.listing-changed, asynchrone) : première lecture attendue par sondage borné.
        var windowFrom = new DateTimeOffset(tomorrow, TimeSpan.Zero);
        var windowTo = windowFrom.AddDays(1);
        var slots = await SlotsAsync(professionalId, actId, windowFrom, windowTo, untilNotEmpty: true);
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

    // ---- Lectures publiques et délégations --------------------------------------------------------------------------------------------------------

    private sealed record SearchItem(string Kind, Guid Id, DateTimeOffset? NextAvailableAt);

    private Task<List<ProfessionalPublisher.SlotRow>> SlotsAsync(Guid professionalId, Guid actId, DateTimeOffset from, DateTimeOffset to, bool untilNotEmpty = false) =>
        _publisher.SlotsAsync(professionalId, actId, from, to, untilNotEmpty);

    private Task<HttpResponseMessage> SendAsync(string token, HttpMethod method, string path, object? body = null, bool idempotent = false, Guid? establishment = null) =>
        _publisher.SendAsync(token, method, path, body, idempotent, establishment);

    private Task<HttpResponseMessage> GetAnonymousAsync(string path) => _publisher.GetAnonymousAsync(path);

    private static Task<JsonElement> ReadAsync(HttpResponseMessage response) => ProfessionalPublisher.ReadAsync(response);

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
}
