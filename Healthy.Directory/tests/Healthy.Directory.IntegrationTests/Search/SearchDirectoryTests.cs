using System.Net;
using System.Text.Json;
using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Application.Commands.RebuildSearch;
using Healthy.Directory.IntegrationTests.Infrastructure;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Compliance;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Shared.Testing.Containers;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Directory.IntegrationTests.Search;

/// <summary>
/// Recherche publique et fiches (itération 14, D3, D5, D6) sur PostgreSQL + PostGIS réels, par l'API anonyme : CT-14-001 à CT-14-009, CT-14-015, CT-14-016. Les praticiens
/// arrivent par les événements de Staff, la disponibilité par <c>appointment.slots-changed</c>, la couverture CMU par <c>compliance.coverage-catalog-imported</c>.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class SearchDirectoryTests(PostGisFixture postgis)
{
    private static readonly SiteSpec NiangonA = new("Site A Niangon", "yopougon", "yopougon-niangon", 5.340, -4.090, "Face a la pharmacie Niangon");
    private static readonly SiteSpec SelmerB = new("Site B Selmer", "yopougon", "yopougon-selmer", 5.300, -4.050, "Derriere le marche");
    private static readonly SiteSpec Riviera = new("Site Riviera", "cocody", "cocody-riviera-2", 5.360, -3.980, "Pres du carrefour");

    private sealed record Standard(SearchWorld World, Guid E1, Guid E1SiteA, Guid E1SiteB, Guid E2, Guid E2Site, Guid P1, Guid P2, Guid P3);

    private async Task<Standard> StandardAsync()
    {
        var world = await SearchWorld.CreateAsync(postgis);
        var (e1, e1Sites) = await world.CreateEstablishmentAsync("Clinique Sainte-Marie", NiangonA, SelmerB);
        var (e2, e2Sites) = await world.CreateEstablishmentAsync("Centre Medical Riviera", Riviera);
        var (p1, p2, p3) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await world.AddPractitionerAsync(p1, e1, "Awa Koné", "pediatrie", "female", 15000, deposit: 5000, cmuCovered: true);
        await world.AddPractitionerAsync(p1, e2, "Awa Koné", "pediatrie", "female", 18000);
        await world.AddPractitionerAsync(p2, e1, "Yao Kouassi", "cardiologie", "male", 25000);
        await world.AddPractitionerAsync(p3, e2, "Fatou Traoré", "pediatrie", "female", 10000);
        return new Standard(world, e1, e1Sites[0], e1Sites[1], e2, e2Sites[0], p1, p2, p3);
    }

    private static async Task<IReadOnlyList<(string Name, string Kind)>> ItemsAsync(SearchWorld world, string query = "") =>
        (await world.SearchAsync(query)).GetProperty("items").EnumerateArray().Select(i => (i.GetProperty("displayName").GetString()!, i.GetProperty("kind").GetString()!)).ToList();

    private static async Task<IReadOnlyList<string>> ProfessionalsAsync(SearchWorld world, string query = "") =>
        (await ItemsAsync(world, query)).Where(i => i.Kind == "professional").Select(i => i.Name).ToList();

    [Fact]
    public async Task Given_PublishedPractitioners_When_SearchingByTextWithoutAccentAndWithATypo_Then_PediatriciansAreFoundByNameSpecialtyAndEstablishment()
    {
        await using var s = (await StandardAsync()).World;

        (await ProfessionalsAsync(s, "q=pediatre")).ShouldBe(["Awa Koné", "Fatou Traoré"], ignoreOrder: true);
        (await ProfessionalsAsync(s, "q=Pédiatre")).ShouldBe(["Awa Koné", "Fatou Traoré"], ignoreOrder: true);
        (await ProfessionalsAsync(s, "q=pediatrr")).ShouldBe(["Awa Koné", "Fatou Traoré"], ignoreOrder: true);
        (await ProfessionalsAsync(s, "q=kone")).ShouldBe(["Awa Koné"]);
        (await ProfessionalsAsync(s, "q=Sainte-Marie")).ShouldBe(["Awa Koné", "Yao Kouassi"], ignoreOrder: true);
        (await ItemsAsync(s, "q=Sainte-Marie")).ShouldContain(("Clinique Sainte-Marie", "establishment"));
        (await ItemsAsync(s, "q=zzzzzz")).ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_CommuneAndNeighbourhood_When_Searching_Then_OnlyThatPlaceAnswersAndTheDefaultOrderIsByName()
    {
        await using var s = (await StandardAsync()).World;

        (await ProfessionalsAsync(s, "commune=yopougon")).ShouldBe(["Awa Koné", "Yao Kouassi"]);
        (await ProfessionalsAsync(s, "commune=cocody")).ShouldBe(["Awa Koné", "Fatou Traoré"]);
        (await ProfessionalsAsync(s, "neighbourhood=yopougon-selmer")).ShouldBe(["Awa Koné", "Yao Kouassi"]);
        (await ProfessionalsAsync(s, "neighbourhood=cocody-riviera-2&specialty=cardiologie")).ShouldBeEmpty();
        // Sans disponibilité connue ni position, le tri par défaut retombe sur le nom (D1) ; sans filtre de lieu, toutes les entrées publiées répondent (RG-022).
        (await ProfessionalsAsync(s)).ShouldBe(["Awa Koné", "Fatou Traoré", "Yao Kouassi"]);
    }

    [Fact]
    public async Task Given_APosition_When_Searching_Then_DistancesAreReturnedTheDefaultRadiusIsFiveKilometresAndTheBoundsAreChecked()
    {
        await using var s = (await StandardAsync()).World;
        const string position = "lat=5.341&lon=-4.091";

        var around = (await s.SearchAsync(position)).GetProperty("items").EnumerateArray().ToList();
        around.ShouldAllBe(i => i.GetProperty("distanceMeters").GetInt32() <= 5000);
        around.Select(i => i.GetProperty("displayName").GetString()).ShouldNotContain("Fatou Traoré");
        around.Single(i => i.GetProperty("displayName").GetString() == "Yao Kouassi").GetProperty("distanceMeters").GetInt32().ShouldBeInRange(1, 400);
        // Position du site retenu (contrat : DirectoryEntry.location).
        var yao = around.Single(i => i.GetProperty("displayName").GetString() == "Yao Kouassi").GetProperty("location");
        yao.GetProperty("latitude").GetDouble().ShouldBe(5.340, 0.0001);
        yao.GetProperty("longitude").GetDouble().ShouldBe(-4.090, 0.0001);

        (await ProfessionalsAsync(s, position + "&radiusKm=20")).ShouldContain("Fatou Traoré");
        var byDistance = await ProfessionalsAsync(s, position + "&radiusKm=20&sort=distance");
        byDistance.Take(2).ShouldBe(["Awa Koné", "Yao Kouassi"], ignoreOrder: true);
        byDistance.Last().ShouldBe("Fatou Traoré");

        // Sans position, aucune distance n'est renvoyée.
        (await s.SearchAsync("commune=yopougon")).GetProperty("items").EnumerateArray().ShouldAllBe(i => i.GetRawText().IndexOf("distanceMeters", StringComparison.Ordinal) < 0);

        foreach (var invalid in new[] { "lat=5.3", "lon=-4", "lat=5.3&lon=-4&radiusKm=0", "lat=5.3&lon=-4&radiusKm=51", "sort=distance", "lat=95&lon=0", "maxFeeXof=-1", "mode=fax", "gender=x", "sort=popularity" })
        {
            var response = await s.Client.GetAsync("/api/v1/directory/search?" + invalid);
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, invalid);
            (await response.Content.ReadAsStringAsync()).ShouldContain("directory.invalid_search", customMessage: invalid);
        }
    }

    [Fact]
    public async Task Given_CombinedFilters_When_Searching_Then_EveryResultSatisfiesEveryFilter()
    {
        var standard = await StandardAsync();
        await using var s = standard.World;
        await s.SendAsync(new CoverageCatalogImportedIntegrationEvent { VersionId = Guid.NewGuid(), ReferenceDate = new DateOnly(2026, 12, 1), ImportedAt = DateTime.UtcNow, ConventionedEstablishmentIds = [standard.E2] });

        (await ProfessionalsAsync(s, "acceptsCmu=true")).ShouldBe(["Awa Koné", "Fatou Traoré"], ignoreOrder: true);
        (await ProfessionalsAsync(s, "maxFeeXof=12000")).ShouldBe(["Fatou Traoré"]);
        (await ProfessionalsAsync(s, "gender=male")).ShouldBe(["Yao Kouassi"]);
        (await ProfessionalsAsync(s, "specialty=cardiologie")).ShouldBe(["Yao Kouassi"]);
        (await ProfessionalsAsync(s, "mode=in_person")).Count.ShouldBe(3);
        (await ItemsAsync(s, "mode=teleconsultation")).ShouldBeEmpty();

        var combined = (await s.SearchAsync("specialty=pediatrie&gender=female&maxFeeXof=12000&acceptsCmu=true&commune=cocody&mode=in_person")).GetProperty("items").EnumerateArray().ToList();
        combined.Select(i => i.GetProperty("displayName").GetString()).ShouldBe(["Centre Medical Riviera", "Fatou Traoré"], ignoreOrder: true);
        combined.ShouldAllBe(i => i.GetProperty("acceptsCmu").GetBoolean() && i.GetProperty("feeMinXof").GetInt32() <= 12000 && i.GetProperty("commune").GetString() == "cocody");

        // Retrait du catalogue en vigueur : une version plus récente sans l'établissement.
        await s.SendAsync(new CoverageCatalogImportedIntegrationEvent { VersionId = Guid.NewGuid(), ImportedAt = DateTime.UtcNow.AddMinutes(1), ConventionedEstablishmentIds = [] });
        (await ItemsAsync(s, "acceptsCmu=true")).ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_UnpublishableProfiles_When_Searching_Then_SuspendedWithdrawnWithoutActAndUnpublishedEstablishmentAreAbsent()
    {
        var standard = await StandardAsync();
        await using var s = standard.World;

        // Suspendu puis réhabilité (RG-020).
        await s.SendAsync(new ProfessionalSuspendedIntegrationEvent { ProfessionalId = standard.P3, Reason = "Controle", OccurredOn = DateTime.UtcNow.AddMinutes(1) });
        (await ProfessionalsAsync(s, "commune=cocody")).ShouldBe(["Awa Koné"]);
        (await s.Client.GetAsync($"/api/v1/directory/professionals/{standard.P3}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await s.SendAsync(new ProfessionalVerifiedIntegrationEvent { ProfessionalId = standard.P3, OccurredOn = DateTime.UtcNow.AddMinutes(2) });
        (await ProfessionalsAsync(s, "commune=cocody")).ShouldBe(["Awa Koné", "Fatou Traoré"]);

        // Vérification retirée.
        await s.SendAsync(new ProfessionalVerificationWithdrawnIntegrationEvent { ProfessionalId = standard.P2, OccurredOn = DateTime.UtcNow.AddMinutes(3) });
        (await ProfessionalsAsync(s)).ShouldNotContain("Yao Kouassi");

        // Praticien sans acte : vérifié, membre, profil, mais aucun acte.
        var withoutAct = Guid.NewGuid();
        foreach (var integrationEvent in s.PractitionerEvents(withoutAct, standard.E1, "Sans Acte", "pediatrie", "male", 1000).Where(e => e is not ActChangedIntegrationEvent))
            await s.SendAsync(integrationEvent);
        (await ProfessionalsAsync(s)).ShouldNotContain("Sans Acte");
        // Son premier acte le fait apparaître ; sa suppression le retire.
        var actId = Guid.NewGuid();
        await s.SendAsync(new ActChangedIntegrationEvent { ActId = actId, ProfessionalId = withoutAct, EstablishmentId = standard.E1, Label = "Consultation", DurationMinutes = 20, FeeXof = 7000, OccurredOn = DateTime.UtcNow });
        (await ProfessionalsAsync(s)).ShouldContain("Sans Acte");
        await s.SendAsync(new ActChangedIntegrationEvent { ActId = actId, ProfessionalId = withoutAct, EstablishmentId = standard.E1, Deleted = true, OccurredOn = DateTime.UtcNow.AddMinutes(1) });
        (await ProfessionalsAsync(s)).ShouldNotContain("Sans Acte");

        // Établissement suspendu : ses lignes disparaissent (un praticien d'un autre établissement reste), fiche introuvable.
        var suspended = await s.Client.SendAsAsync(TestIdentity.PlatformAdmin, HttpMethod.Post, $"/api/v1/establishments/{standard.E2}/suspend", new { reason = "Controle", cancelUpcomingAppointments = false });
        suspended.StatusCode.ShouldBe(HttpStatusCode.OK, await suspended.Content.ReadAsStringAsync());
        (await ProfessionalsAsync(s, "commune=cocody")).ShouldBeEmpty();
        (await s.Client.GetAsync($"/api/v1/directory/establishments/{standard.E2}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await s.Client.GetAsync($"/api/v1/directory/professionals/{standard.P3}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ProfessionalsAsync(s)).ShouldContain("Awa Koné");

        // Un établissement vérifié sans praticien publié (statut verified) n'a pas de fiche.
        var (unpublished, _) = await s.CreateEstablishmentAsync("Cabinet Vide", NiangonA);
        (await s.Client.GetAsync($"/api/v1/directory/establishments/{unpublished}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Given_ListingChanges_When_Recalculating_Then_ListingChangedEventsAreInTheOutboxOnlyWhenNameOrPublicationChanges()
    {
        var standard = await StandardAsync();
        await using var s = standard.World;
        const string Listing = "SELECT count(*) FROM \"OutboxMessages\" WHERE \"RoutingKey\" = 'directory.listing-changed'";
        var afterSetup = await s.CountAsync(Listing);
        afterSetup.ShouldBeGreaterThan(0);
        (await s.CountAsync(Listing + " AND \"PayloadJson\" ILIKE '%Fatou%' AND \"PayloadJson\" ILIKE '%\"published\":true%'")).ShouldBe(1);

        // Rejeu de tous les événements : aucune fiche ne change.
        foreach (var integrationEvent in s.PractitionerEvents(standard.P3, standard.E2, "Fatou Traoré", "pediatrie", "female", 10000, at: DateTime.UtcNow.AddMinutes(5)))
            await s.SendAsync(integrationEvent);
        (await s.CountAsync(Listing)).ShouldBe(afterSetup);

        // Changement de nom : un événement ; dépublication : un événement « Published: false ».
        await s.SendAsync(new ProfessionalProfileChangedIntegrationEvent { ProfessionalId = standard.P3, DisplayName = "Fatou Traoré-Diallo", Gender = "female", Profession = "doctor", SpecialtyCodes = ["pediatrie"], OccurredOn = DateTime.UtcNow.AddMinutes(6) });
        (await s.CountAsync(Listing)).ShouldBe(afterSetup + 1);
        await s.SendAsync(new ProfessionalSuspendedIntegrationEvent { ProfessionalId = standard.P3, Reason = "x", OccurredOn = DateTime.UtcNow.AddMinutes(7) });
        (await s.CountAsync(Listing + " AND \"PayloadJson\" ILIKE '%-Diallo%' AND \"PayloadJson\" ILIKE '%\"published\":false%'")).ShouldBe(1);
    }

    [Fact]
    public async Task Given_SlotsChangedEvents_When_Searching_Then_AvailabilityDrivesTheDefaultSortAndTheAvailableBeforeFilter()
    {
        var standard = await StandardAsync();
        await using var s = standard.World;
        var now = DateTime.UtcNow;
        await s.SendAsync(new SlotsChangedIntegrationEvent { ProfessionalId = standard.P1, SiteId = standard.E1SiteA, NextAvailableAt = now.AddDays(2), OccurredOn = now });
        await s.SendAsync(new SlotsChangedIntegrationEvent { ProfessionalId = standard.P3, SiteId = standard.E2Site, NextAvailableAt = now.AddDays(1), OccurredOn = now });

        // Tri par disponibilité (défaut) : Fatou (J+1), Awa (J+2), puis ceux sans disponibilité.
        (await ProfessionalsAsync(s)).ShouldBe(["Fatou Traoré", "Awa Koné", "Yao Kouassi"]);
        var before = Uri.EscapeDataString(now.AddHours(36).ToString("O"));
        (await ProfessionalsAsync(s, $"availableBefore={before}")).ShouldBe(["Fatou Traoré"]);
        var entry = (await s.SearchAsync($"availableBefore={before}&q=fatou")).GetProperty("items")[0];
        entry.GetProperty("nextAvailableAt").GetDateTime().ShouldBe(now.AddDays(1), TimeSpan.FromSeconds(1));

        // Un événement plus ancien est ignoré ; un événement sans disponibilité efface la valeur.
        await s.SendAsync(new SlotsChangedIntegrationEvent { ProfessionalId = standard.P3, SiteId = standard.E2Site, NextAvailableAt = now.AddDays(9), OccurredOn = now.AddMinutes(-5) });
        (await ProfessionalsAsync(s, $"availableBefore={before}")).ShouldBe(["Fatou Traoré"]);
        await s.SendAsync(new SlotsChangedIntegrationEvent { ProfessionalId = standard.P3, SiteId = standard.E2Site, NextAvailableAt = null, OccurredOn = now.AddMinutes(5) });
        (await ProfessionalsAsync(s, $"availableBefore={before}")).ShouldBeEmpty();
        (await ProfessionalsAsync(s)).ShouldBe(["Awa Koné", "Fatou Traoré", "Yao Kouassi"]);

        // Tri par tarif : 10 000, 15 000, 25 000.
        (await ProfessionalsAsync(s, "sort=fee")).ShouldBe(["Fatou Traoré", "Awa Koné", "Yao Kouassi"]);
    }

    [Fact]
    public async Task Given_ManyPractitionersAndAMultiSitePractitioner_When_Paginating_Then_PagesHaveTwentyEntriesFieldsAreReducedAndNobodyAppearsTwice()
    {
        var standard = await StandardAsync();
        await using var s = standard.World;
        for (var i = 0; i < 22; i++)
            await s.AddPractitionerAsync(Guid.NewGuid(), standard.E1, $"Praticien {i:00}", "pediatrie", i % 2 == 0 ? "female" : "male", 5000 + i);

        var first = await s.SearchAsync();
        first.GetProperty("items").GetArrayLength().ShouldBe(20);
        first.GetProperty("page").GetInt32().ShouldBe(1);
        first.GetProperty("pageSize").GetInt32().ShouldBe(20);
        var total = first.GetProperty("totalCount").GetInt32();
        total.ShouldBeGreaterThanOrEqualTo(27);
        (await s.SearchAsync("page=2")).GetProperty("items").GetArrayLength().ShouldBe(total - 20);
        (await s.SearchAsync("page=99")).GetProperty("totalCount").GetInt32().ShouldBe(total);

        var all = (await s.SearchAsync("pageSize=100")).GetProperty("items").EnumerateArray().ToList();
        all.Count.ShouldBe(total);
        all.Count(i => i.GetProperty("displayName").GetString() == "Awa Koné").ShouldBe(1);
        all.Select(i => (i.GetProperty("kind").GetString(), i.GetProperty("id").GetGuid())).Distinct().Count().ShouldBe(total);

        var reduced = (await s.SearchAsync("fields=displayName,feeMinXof&pageSize=5")).GetProperty("items")[0];
        reduced.EnumerateObject().Select(p => p.Name).Order().ShouldBe(["displayName", "feeMinXof", "id", "kind"]);

        var tooBig = await s.Client.GetAsync("/api/v1/directory/search?pageSize=101");
        tooBig.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await tooBig.Content.ReadAsStringAsync()).ShouldContain("directory.invalid_search");
    }

    [Fact]
    public async Task Given_PublishedProfessionalInTwoEstablishments_When_GettingThePublicProfile_Then_SitesActsFeeAndBadgeAreServed()
    {
        var standard = await StandardAsync();
        await using var s = standard.World;

        var response = await s.Client.GetAsync($"/api/v1/directory/professionals/{standard.P1}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var profile = await SearchWorld.ReadAsync(response);

        profile.GetProperty("displayName").GetString().ShouldBe("Awa Koné");
        profile.GetProperty("gender").GetString().ShouldBe("female");
        profile.GetProperty("verified").GetBoolean().ShouldBeTrue();
        profile.GetProperty("specialties").EnumerateArray().Select(e => e.GetString()).ShouldBe(["pediatrie"]);
        profile.GetProperty("feeMinXof").GetInt32().ShouldBe(15000);
        var sites = profile.GetProperty("practiceSites").EnumerateArray().ToList();
        sites.Count.ShouldBe(3);
        sites.Select(x => x.GetProperty("establishmentName").GetString()).Distinct().Order().ShouldBe(["Centre Medical Riviera", "Clinique Sainte-Marie"]);
        var niangon = sites.Single(x => x.GetProperty("name").GetString() == "Site A Niangon");
        niangon.GetProperty("landmark").GetString().ShouldBe("Face a la pharmacie Niangon");
        niangon.GetProperty("location").GetProperty("latitude").GetDouble().ShouldBe(5.340, 0.0001);
        niangon.GetProperty("openingHours").GetProperty("monday")[0].GetString().ShouldBe("08:00-17:00");
        var acts = profile.GetProperty("acts").EnumerateArray().ToList();
        acts.Count.ShouldBe(2);
        var withDeposit = acts.Single(a => a.GetProperty("feeXof").GetInt32() == 15000);
        withDeposit.GetProperty("depositXof").GetInt32().ShouldBe(5000);
        withDeposit.GetProperty("cmuCovered").GetBoolean().ShouldBeTrue();
        acts.ShouldAllBe(a => a.GetProperty("onlineBooking").GetBoolean());

        var unknown = await s.Client.GetAsync($"/api/v1/directory/professionals/{Guid.NewGuid()}");
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await unknown.Content.ReadAsStringAsync()).ShouldContain("directory.not_found");
    }

    [Fact]
    public async Task Given_AnActNotBookableOnline_When_GettingTheProfessionalProfile_Then_OnlineBookingIsFalseOnThatActOnly()
    {
        var standard = await StandardAsync();
        await using var s = standard.World;
        var actId = Guid.NewGuid();
        await s.SendAsync(new ActChangedIntegrationEvent
        {
            ActId = actId,
            ProfessionalId = standard.P1,
            EstablishmentId = standard.E1,
            Label = "Visite a domicile",
            DurationMinutes = 60,
            FeeXof = 30000,
            DepositXof = 0,
            CmuCovered = false,
            OnlineBooking = false,
            OccurredOn = DateTime.UtcNow.AddMinutes(1)
        });

        var profile = await SearchWorld.ReadAsync(await s.Client.GetAsync($"/api/v1/directory/professionals/{standard.P1}"));

        var acts = profile.GetProperty("acts").EnumerateArray().ToList();
        acts.Single(a => a.GetProperty("id").GetGuid() == actId).GetProperty("onlineBooking").GetBoolean().ShouldBeFalse();
        acts.Count(a => a.GetProperty("onlineBooking").GetBoolean()).ShouldBe(acts.Count - 1);
    }

    [Fact]
    public async Task Given_PublishedEstablishment_When_GettingThePublicProfile_Then_SitesPractitionersPaymentMeansAndCmuAreServed()
    {
        var standard = await StandardAsync();
        await using var s = standard.World;
        await s.SendAsync(new CoverageCatalogImportedIntegrationEvent { VersionId = Guid.NewGuid(), ImportedAt = DateTime.UtcNow, ConventionedEstablishmentIds = [standard.E1] });
        var admin = TestIdentity.EstablishmentAdmin("kc-admin-e1", standard.E1);
        // Le paramétrage d'un établissement par un autre que son créateur est refusé par l'ABAC (404) : l'accès passe par le créateur du monde de test.
        await using (var connection = await DirectoryDatabase.OpenAsync(s.Database.AdminConnectionString))
            await DirectoryDatabase.ExecuteAsync(connection, "UPDATE \"EstablishmentSettings\" SET \"DepositPercent\" = 20 WHERE \"EstablishmentId\" = @id", ("id", standard.E1));
        await s.SendAsync(new MembershipChangedIntegrationEvent { MembershipId = Guid.NewGuid(), ProfessionalId = standard.P3, Roles = ["receptionist"], Status = "active", EstablishmentId = standard.E1 });
        _ = admin;

        var response = await s.Client.GetAsync($"/api/v1/directory/establishments/{standard.E1}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var profile = await SearchWorld.ReadAsync(response);

        profile.GetProperty("name").GetString().ShouldBe("Clinique Sainte-Marie");
        profile.GetProperty("kind").GetString().ShouldBe("clinic");
        profile.GetProperty("verified").GetBoolean().ShouldBeTrue();
        profile.GetProperty("acceptsCmu").GetBoolean().ShouldBeTrue();
        profile.GetProperty("acceptedPaymentMeans").EnumerateArray().Select(e => e.GetString()).ShouldContain("on_site");
        profile.GetProperty("sites").EnumerateArray().Select(x => x.GetProperty("name").GetString()).ShouldBe(["Site A Niangon", "Site B Selmer"]);
        profile.GetProperty("practitioners").EnumerateArray().Select(x => x.GetProperty("displayName").GetString()).ShouldBe(["Awa Koné", "Yao Kouassi"]);
        profile.GetProperty("practitioners").EnumerateArray().ShouldAllBe(x => x.GetProperty("verified").GetBoolean());
    }

    [Fact]
    public async Task Given_ReplayedReorderedAndRebuiltEvents_When_Comparing_Then_TheProjectionIsIdenticalAndEventFree()
    {
        var standard = await StandardAsync();
        await using var s = standard.World;
        var reference = await s.SnapshotAsync();
        reference.ShouldNotBeNullOrWhiteSpace();
        const string Listing = "SELECT count(*) FROM \"OutboxMessages\" WHERE \"RoutingKey\" = 'directory.listing-changed'";
        var events = await s.CountAsync(Listing);

        // Rejeu : mêmes événements, même date.
        var at = DateTime.UtcNow.AddHours(1);
        foreach (var integrationEvent in s.PractitionerEvents(standard.P2, standard.E1, "Yao Kouassi", "cardiologie", "male", 25000, at: at))
            await s.SendAsync(integrationEvent);
        (await s.SnapshotAsync()).ShouldBe(reference);
        (await s.CountAsync(Listing)).ShouldBe(events);

        // Reconstruction complète, deux fois, identique ; après effacement complet de la projection, elle revient à l'identique (CT-14-016).
        using (var scope = s.Factory.Services.CreateScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<RebuildSearchCommand, Result<int>>>();
            (await handler.HandleAsync(new RebuildSearchCommand(), CancellationToken.None)).Value.ShouldBe(2);
            (await handler.HandleAsync(new RebuildSearchCommand(), CancellationToken.None)).Value.ShouldBe(2);
        }

        (await s.SnapshotAsync()).ShouldBe(reference);
        (await s.CountAsync(Listing)).ShouldBe(events);
        await using (var connection = await DirectoryDatabase.OpenAsync(s.Database.AdminConnectionString))
            await DirectoryDatabase.ExecuteAsync(connection, "DELETE FROM \"SearchEntries\"");
        (await s.SnapshotAsync()).ShouldBeEmpty();
        using (var scope = s.Factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ICommandHandler<RebuildSearchCommand, Result<int>>>().HandleAsync(new RebuildSearchCommand(), CancellationToken.None);
        (await s.SnapshotAsync()).ShouldBe(reference);
    }


    [Fact]
    public async Task Given_ActReassignedToAnotherPractitioner_When_ActChangedIsConsumed_Then_TheActMovesAndBothRowsAreRecalculated()
    {
        var standard = await StandardAsync();
        await using var s = standard.World;
        // Nouveau praticien de la même clinique, sans acte : absent de la recherche (RG-020).
        var p4 = Guid.NewGuid();
        foreach (var integrationEvent in s.PractitionerEvents(p4, standard.E1, "Fatou Diallo", "cardiologie", "female", 40000).Where(e => e is not ActChangedIntegrationEvent))
            await s.SendAsync(integrationEvent);
        (await ProfessionalsAsync(s)).ShouldNotContain("Fatou Diallo");

        // L'unique acte de Yao Kouassi (P2) est réattribué à P4 (updateAct le permet) : même identifiant d'acte, même établissement.
        var yaoAct = s.PractitionerEvents(standard.P2, standard.E1, "Yao Kouassi", "cardiologie", "male", 25000).OfType<ActChangedIntegrationEvent>().Single();
        await s.SendAsync(yaoAct with { ProfessionalId = p4, FeeXof = 40000, OccurredOn = DateTime.UtcNow.AddMinutes(5) });

        var items = (await s.SearchAsync()).GetProperty("items").EnumerateArray().Where(i => i.GetProperty("kind").GetString() == "professional").ToList();
        items.Select(i => i.GetProperty("displayName").GetString()).ShouldNotContain("Yao Kouassi");
        items.Single(i => i.GetProperty("displayName").GetString() == "Fatou Diallo").GetProperty("feeMinXof").GetInt32().ShouldBe(40000);
    }

    [Fact]
    public async Task Given_ExactProjection_When_RebuildingWithRepublish_Then_EveryPublishedTargetEmitsListingChanged()
    {
        var standard = await StandardAsync();
        await using var s = standard.World;
        // Praticien connu (profil) mais non publié : sa fiche est republiée « non publiée ».
        var unpublished = Guid.NewGuid();
        await s.SendAsync(new ProfessionalProfileChangedIntegrationEvent { ProfessionalId = unpublished, DisplayName = "Non Publié", Profession = "doctor", SpecialtyCodes = ["pediatrie"], OccurredOn = DateTime.UtcNow });
        const string Listing = "SELECT count(*) FROM \"OutboxMessages\" WHERE \"RoutingKey\" = 'directory.listing-changed'";
        var before = await s.CountAsync(Listing);
        var reference = await s.SnapshotAsync();

        using (var scope = s.Factory.Services.CreateScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<RebuildSearchCommand, Result<int>>>();
            // Sans l'option, une projection exacte n'émet rien.
            (await handler.HandleAsync(new RebuildSearchCommand(), CancellationToken.None)).IsSuccess.ShouldBeTrue();
            (await s.CountAsync(Listing)).ShouldBe(before);

            (await handler.HandleAsync(new RebuildSearchCommand(Republish: true), CancellationToken.None)).IsSuccess.ShouldBeTrue();
        }

        // 2 établissements et 3 praticiens publiés, plus 1 praticien connu non publié.
        (await s.CountAsync(Listing)).ShouldBe(before + 6);
        (await s.CountAsync("SELECT count(*) FROM \"OutboxMessages\" WHERE \"RoutingKey\" = 'directory.listing-changed' AND \"PayloadJson\" ILIKE '%\"published\":false%' AND \"PayloadJson\" ILIKE '%Non Publi%'")).ShouldBe(1);
        (await s.SnapshotAsync()).ShouldBe(reference);
    }
    [Fact]
    public async Task Given_TheSameEventsInReverseOrder_When_Projecting_Then_TheResultIsTheSameAsInTheNaturalOrder()
    {
        string natural;
        await using (var forward = await SearchWorld.CreateAsync(postgis))
        {
            var (e1, _) = await forward.CreateEstablishmentAsync("Clinique Sainte-Marie", NiangonA);
            foreach (var integrationEvent in forward.PractitionerEvents(Guid.NewGuid(), e1, "Awa Koné", "pediatrie", "female", 15000))
                await forward.SendAsync(integrationEvent);
            natural = await forward.SnapshotAsync();
        }

        await using var reverse = await SearchWorld.CreateAsync(postgis);
        var (e, _) = await reverse.CreateEstablishmentAsync("Clinique Sainte-Marie", NiangonA);
        foreach (var integrationEvent in reverse.PractitionerEvents(Guid.NewGuid(), e, "Awa Koné", "pediatrie", "female", 15000).Reverse())
            await reverse.SendAsync(integrationEvent);

        natural.ShouldNotBeNullOrWhiteSpace();
        (await reverse.SnapshotAsync()).ShouldBe(natural);
    }

    [Fact]
    public async Task Given_TwoEstablishments_When_RecalculatingOne_Then_TheRowsOfTheOtherAreUntouchedAndSitesNeverCross()
    {
        var standard = await StandardAsync();
        await using var s = standard.World;
        var e1Rows = $"SELECT count(*) FROM \"SearchEntries\" WHERE \"EstablishmentId\" = '{standard.E1}'";
        var before = await s.CountAsync(e1Rows);

        using (var scope = s.Factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ISearchProjector>().RebuildEstablishmentAsync(standard.E2);

        (await s.CountAsync(e1Rows)).ShouldBe(before);
        (await s.CountAsync($"SELECT count(*) FROM \"SearchEntries\" WHERE \"EstablishmentId\" = '{standard.E2}' AND \"SiteId\" IN ('{standard.E1SiteA}', '{standard.E1SiteB}')")).ShouldBe(0);
        (await s.CountAsync($"SELECT count(*) FROM \"SearchEntries\" WHERE \"EstablishmentId\" = '{standard.E1}' AND \"SiteId\" = '{standard.E2Site}'")).ShouldBe(0);

        // Un établissement inconnu n'a aucune ligne et ne produit rien.
        using (var scope = s.Factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ISearchProjector>().RebuildEstablishmentAsync(Guid.NewGuid());
        (await s.CountAsync("SELECT count(*) FROM \"SearchEntries\"")).ShouldBeGreaterThan(0);
    }

    private const string Niangon = "lat=5.341&lon=-4.091&radiusKm=20";

    private static SiteSpec Principal(SiteSpec place) => place with { Name = "Site principal" };

    /// <summary>
    /// Praticien et établissement à deux sites de même nom. <c>Low</c> est le site dont l'identifiant est le plus petit : sans autre critère, c'est lui que l'ancien tri
    /// retenait. Les tests posent la bonne réponse sur <c>High</c> pour forcer le mauvais choix.
    /// </summary>
    private sealed record TwoSites(SearchWorld World, Guid Professional, Guid Establishment, Guid Low, Guid High);

    private async Task<TwoSites> TwoSitesAsync(SiteSpec first, SiteSpec second)
    {
        var world = await SearchWorld.CreateAsync(postgis);
        var (establishment, sites) = await world.CreateEstablishmentAsync("Clinique Sainte-Marie", Principal(first), Principal(second));
        var professional = Guid.NewGuid();
        await world.AddPractitionerAsync(professional, establishment, "Awa Koné", "pediatrie", "female", 15000);
        // L'ordre des uuid de PostgreSQL est celui de leur écriture canonique.
        var ordered = sites.OrderBy(id => id.ToString(), StringComparer.Ordinal).ToList();
        return new TwoSites(world, professional, establishment, ordered[0], ordered[1]);
    }

    private static Task AvailableAsync(SearchWorld world, Guid professionalId, Guid siteId, DateTime at) =>
        world.SendAsync(new SlotsChangedIntegrationEvent { ProfessionalId = professionalId, SiteId = siteId, NextAvailableAt = at, OccurredOn = DateTime.UtcNow });

    private static async Task<IReadOnlyList<JsonElement>> EntriesAsync(SearchWorld world, string query) =>
        (await world.SearchAsync(query)).GetProperty("items").EnumerateArray().ToList();

    private static Guid SiteOf(JsonElement entry) => entry.GetProperty("siteId").GetGuid();

    [Theory]
    [InlineData("")]
    [InlineData("sort=availability")]
    [InlineData("sort=fee")]
    public async Task Given_TwoSitesAndNoPosition_When_Searching_Then_TheSiteWithTheSoonestAvailabilityRepresentsTheEntry(string query)
    {
        var s = await TwoSitesAsync(NiangonA, Riviera);
        await using var world = s.World;
        var now = DateTime.UtcNow;

        // Un seul site disponible : le site sans disponibilité passe en dernier.
        await AvailableAsync(world, s.Professional, s.High, now.AddDays(3));
        var entries = await EntriesAsync(world, query);
        entries.Count.ShouldBe(2);
        entries.ShouldAllBe(e => SiteOf(e) == s.High);

        // Deux sites disponibles : la disponibilité la plus proche l'emporte.
        await AvailableAsync(world, s.Professional, s.Low, now.AddDays(2));
        await AvailableAsync(world, s.Professional, s.High, now.AddDays(1));
        entries = await EntriesAsync(world, query);
        entries.ShouldAllBe(e => SiteOf(e) == s.High);
        entries.ShouldAllBe(e => (e.GetProperty("nextAvailableAt").GetDateTime() - now.AddDays(1)).Duration() < TimeSpan.FromSeconds(1));
    }

    [Theory]
    [InlineData(Niangon)]
    [InlineData(Niangon + "&sort=availability")]
    public async Task Given_APosition_When_SortingByAvailability_Then_TheSoonestSiteWinsOverTheNearestOne(string query)
    {
        var s = await TwoSitesAsync(NiangonA, Riviera);
        await using var world = s.World;
        var riviera = (await world.CountAsync("SELECT count(*) FROM \"SearchEntries\" WHERE \"SiteId\" = @site AND \"Kind\" = 'professional' AND \"Latitude\" > 5.35", ("site", s.High))) == 1 ? s.High : s.Low;
        var niangon = riviera == s.High ? s.Low : s.High;
        var now = DateTime.UtcNow;
        await AvailableAsync(world, s.Professional, niangon, now.AddDays(2));
        await AvailableAsync(world, s.Professional, riviera, now.AddDays(1));

        var entries = await EntriesAsync(world, query);
        entries.Count.ShouldBe(2);
        entries.ShouldAllBe(e => SiteOf(e) == riviera && e.GetProperty("distanceMeters").GetInt32() > 5000);

        // Le tri par distance (et par tarif, avec position) garde le site le plus proche.
        foreach (var sort in new[] { "distance", "fee" })
            (await EntriesAsync(world, Niangon + "&sort=" + sort)).ShouldAllBe(e => SiteOf(e) == niangon && e.GetProperty("distanceMeters").GetInt32() < 500);
    }

    [Theory]
    [InlineData("sort=distance")]
    [InlineData("sort=fee")]
    public async Task Given_TwoSitesAtTheSameDistance_When_SortingByDistance_Then_AvailabilityBreaksTheTie(string sort)
    {
        var s = await TwoSitesAsync(NiangonA, NiangonA);
        await using var world = s.World;
        await AvailableAsync(world, s.Professional, s.High, DateTime.UtcNow.AddDays(1));

        var entries = await EntriesAsync(world, Niangon + "&" + sort);
        entries.Count.ShouldBe(2);
        entries.ShouldAllBe(e => SiteOf(e) == s.High);
    }

    [Fact]
    public async Task Given_PractitionersWithTwoSites_When_FilteringByDateAndPaging_Then_SiteTotalAndOrderStayConsistent()
    {
        var world = await SearchWorld.CreateAsync(postgis);
        await using var _ = world;
        var (e1, e1Sites) = await world.CreateEstablishmentAsync("Cabinet Niangon", Principal(NiangonA));
        var (e2, e2Sites) = await world.CreateEstablishmentAsync("Cabinet Riviera", Principal(Riviera));
        var now = DateTime.UtcNow;
        var expected = new List<Guid>();
        var expectedSites = new Dictionary<Guid, Guid>();
        foreach (var rank in new[] { 1, 2, 3 })
        {
            var professional = Guid.NewGuid();
            await world.AddPractitionerAsync(professional, e1, "Praticien " + rank, "pediatrie", "female", 15000);
            await world.AddPractitionerAsync(professional, e2, "Praticien " + rank, "pediatrie", "female", 15000);
            // Le site le plus tôt disponible alterne : aucun ordre de site ne peut répondre juste par hasard.
            var (soon, late) = rank % 2 == 0 ? (e2Sites[0], e1Sites[0]) : (e1Sites[0], e2Sites[0]);
            await AvailableAsync(world, professional, soon, now.AddDays(rank));
            await AvailableAsync(world, professional, late, now.AddDays(rank + 10));
            expected.Add(professional);
            expectedSites[professional] = soon;
        }

        var seen = new List<JsonElement>();
        foreach (var page in new[] { 1, 2, 3 })
        {
            var result = await world.SearchAsync($"specialty=pediatrie&pageSize=2&page={page}&availableBefore={Uri.EscapeDataString(now.AddDays(20).ToString("O"))}");
            result.GetProperty("totalCount").GetInt32().ShouldBe(5);
            seen.AddRange(result.GetProperty("items").EnumerateArray());
        }

        var professionals = seen.Where(e => e.GetProperty("kind").GetString() == "professional").ToList();
        professionals.Select(e => e.GetProperty("id").GetGuid()).ShouldBe(expected);
        professionals.ShouldAllBe(e => SiteOf(e) == expectedSites[e.GetProperty("id").GetGuid()]);
        seen.Select(e => e.GetProperty("id").GetGuid()).ShouldBeUnique();

        // « Disponible avant » ne retient que les sites antérieurs à la date, et l'entrée est celle de ce site.
        var before = await EntriesAsync(world, "availableBefore=" + Uri.EscapeDataString(now.AddDays(1.5).ToString("O")));
        var only = before.Single(e => e.GetProperty("kind").GetString() == "professional");
        only.GetProperty("id").GetGuid().ShouldBe(expected[0]);
        SiteOf(only).ShouldBe(expectedSites[expected[0]]);
    }
}
