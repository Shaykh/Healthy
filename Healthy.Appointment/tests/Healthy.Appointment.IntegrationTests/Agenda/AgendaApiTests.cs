using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.IntegrationTests.Infrastructure;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Appointment.IntegrationTests.Agenda;

/// <summary>
/// Plages, créneaux publics et blocages par l'API réelle sur PostgreSQL (CT-15-001 à 006, 008, 009, 011) : chevauchement entre établissements par la vue système et le verrou
/// consultatif, concurrence, durée des actes, délai, horizon, plage non réservable, blocage refusé avec la liste des rendez-vous.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class AgendaApiTests(PostgreSqlFixture postgres) : IAsyncLifetime
{
    private AgendaDatabase _database = null!;
    private AgendaApiFactory _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _database = await AgendaDatabase.CreateAsync(postgres);
        _factory = new AgendaApiFactory(_database);
        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    private static object Rule(SeededAgendaEstablishment e, int weekday, string start, string end, Guid[]? acts = null, bool online = true, string? validFrom = null, string? validTo = null) => new
    {
        professionalId = e.ProfessionalId,
        siteId = e.SiteId,
        weekday,
        startTime = start,
        endTime = end,
        actIds = acts ?? [e.Act30Id, e.Act45Id],
        onlineBooking = online,
        validFrom,
        validTo
    };

    private Task<HttpResponseMessage> CreateRuleAsync(SeededAgendaEstablishment e, object body, AgendaIdentity? as_ = null) =>
        _client.SendAsAsync(as_ ?? AgendaIdentity.Practitioner(e.ProfessionalId, e.EstablishmentId), HttpMethod.Post, "/api/v1/availability-rules", body, idempotent: true);

    [Fact]
    public async Task Given_ARuleInOneEstablishment_When_CreatingAnOverlappingRuleInAnother_Then_409WithConflictsButAdjacentAndDisjointAreAccepted()
    {
        var professional = Guid.NewGuid();
        var cabinet = await _database.SeedEstablishmentAsync(professional);
        var clinic = await _database.SeedEstablishmentAsync(professional);
        (await CreateRuleAsync(cabinet, Rule(cabinet, 1, "08:00", "12:00"))).StatusCode.ShouldBe(HttpStatusCode.Created);

        var overlap = await CreateRuleAsync(clinic, Rule(clinic, 1, "11:00", "13:00"));
        overlap.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await overlap.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("code").GetString().ShouldBe("appointment.availability_overlap");
        var conflict = problem.GetProperty("conflicts")[0];
        conflict.GetProperty("weekday").GetInt32().ShouldBe(1);
        conflict.GetProperty("startTime").GetString().ShouldBe("08:00");
        conflict.GetProperty("sameEstablishment").GetBoolean().ShouldBeFalse();
        (await overlap.Content.ReadAsStringAsync()).ShouldNotContain(cabinet.EstablishmentId.ToString());

        (await CreateRuleAsync(clinic, Rule(clinic, 1, "12:00", "14:00"))).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await CreateRuleAsync(clinic, Rule(clinic, 2, "08:00", "12:00"))).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Given_DisjointValidityPeriods_When_CreatingTheSameHoursInAnotherEstablishment_Then_Accepted()
    {
        var professional = Guid.NewGuid();
        var cabinet = await _database.SeedEstablishmentAsync(professional);
        var clinic = await _database.SeedEstablishmentAsync(professional);
        (await CreateRuleAsync(cabinet, Rule(cabinet, 3, "08:00", "12:00", validTo: "2027-01-31"))).StatusCode.ShouldBe(HttpStatusCode.Created);

        (await CreateRuleAsync(clinic, Rule(clinic, 3, "08:00", "12:00", validFrom: "2027-02-01"))).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await CreateRuleAsync(clinic, Rule(clinic, 3, "09:00", "10:00", validFrom: "2027-01-15"))).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Given_TwoConcurrentOverlappingRulesInTwoEstablishments_When_Creating_Then_OnlyOneSucceeds()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var professional = Guid.NewGuid();
            var cabinet = await _database.SeedEstablishmentAsync(professional);
            var clinic = await _database.SeedEstablishmentAsync(professional);

            var results = await Task.WhenAll(
                CreateRuleAsync(cabinet, Rule(cabinet, 4, "08:00", "12:00")),
                CreateRuleAsync(clinic, Rule(clinic, 4, "10:00", "14:00")));

            results.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1, $"attempt {attempt}");
            results.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(1, $"attempt {attempt}");
        }
    }

    [Fact]
    public async Task Given_InvalidRules_When_Creating_Then_400InvalidAvailabilityRule()
    {
        var professional = Guid.NewGuid();
        var e = await _database.SeedEstablishmentAsync(professional);
        var other = await _database.SeedEstablishmentAsync(Guid.NewGuid());

        var bodies = new object[]
        {
            Rule(e, 1, "12:00", "08:00"),
            Rule(e, 9, "08:00", "12:00"),
            Rule(e, 1, "08:00", "12:00", acts: [other.Act30Id]),                    // acte d'un autre praticien et d'un autre établissement
            Rule(e, 1, "08:00", "12:00", validFrom: "2027-02-01", validTo: "2027-01-01"),
            new { professionalId = e.ProfessionalId, siteId = other.SiteId, weekday = 1, startTime = "08:00", endTime = "12:00", actIds = new[] { e.Act30Id } } // site d'un autre établissement
        };

        foreach (var body in bodies)
        {
            var response = await CreateRuleAsync(e, body);
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("appointment.invalid_availability_rule");
        }
    }

    [Fact]
    public async Task Given_ARule_When_UpdatingAndDeleting_Then_TheListFollowsAndAnotherEstablishmentGets404()
    {
        var professional = Guid.NewGuid();
        var e = await _database.SeedEstablishmentAsync(professional);
        var outsider = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        var me = AgendaIdentity.Practitioner(professional, e.EstablishmentId);
        var created = await (await CreateRuleAsync(e, Rule(e, 1, "08:00", "12:00"))).Content.ReadFromJsonAsync<JsonElement>();
        var ruleId = created.GetProperty("id").GetGuid();

        // La plage modifiée ne se compare pas à elle-même.
        var updated = await _client.SendAsAsync(me, HttpMethod.Put, $"/api/v1/availability-rules/{ruleId}", Rule(e, 1, "09:00", "13:00"));
        updated.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await updated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("startTime").GetString().ShouldBe("09:00");

        var list = await _client.SendAsAsync(me, HttpMethod.Get, "/api/v1/availability-rules");
        (await list.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength().ShouldBe(1);

        var foreign = await _client.SendAsAsync(AgendaIdentity.Admin(outsider.EstablishmentId), HttpMethod.Delete, $"/api/v1/availability-rules/{ruleId}");
        foreign.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await _client.SendAsAsync(me, HttpMethod.Delete, $"/api/v1/availability-rules/{ruleId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await (await _client.SendAsAsync(me, HttpMethod.Get, "/api/v1/availability-rules")).Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task Given_TheRoles_When_ManagingARule_Then_PractitionerSecretaryAdminAreAllowedAndAColleagueOrReceptionAreNot()
    {
        var professional = Guid.NewGuid();
        var e = await _database.SeedEstablishmentAsync(professional);
        // Un confrère praticien de l'établissement.
        var colleague = Guid.NewGuid();
        var accessor = new EstablishmentContext();
        await using (var context = _database.NewAppContext(accessor))
        using (accessor.Use(e.EstablishmentId))
        {
            context.EstablishmentPractitioners.Add(AgendaPractitioner.Create(Guid.NewGuid(), e.EstablishmentId, colleague, ["practitioner"], "active", DateTime.UtcNow));
            await context.SaveChangesAsync();
        }

        (await CreateRuleAsync(e, Rule(e, 1, "08:00", "09:00"), AgendaIdentity.Secretary(e.EstablishmentId))).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await CreateRuleAsync(e, Rule(e, 2, "08:00", "09:00"), AgendaIdentity.Admin(e.EstablishmentId))).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await CreateRuleAsync(e, Rule(e, 3, "08:00", "09:00"), AgendaIdentity.Practitioner(colleague, e.EstablishmentId))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await CreateRuleAsync(e, Rule(e, 3, "08:00", "09:00"), AgendaIdentity.Reception(e.EstablishmentId))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await _client.SendAsAsync(null, HttpMethod.Post, "/api/v1/availability-rules", Rule(e, 3, "08:00", "09:00"), idempotent: true)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var foreignProfessional = await CreateRuleAsync(e, new { professionalId = Guid.NewGuid(), siteId = e.SiteId, weekday = 1, startTime = "08:00", endTime = "09:00", actIds = new[] { e.Act30Id } }, AgendaIdentity.Secretary(e.EstablishmentId));
        foreignProfessional.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await foreignProfessional.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("appointment.professional_not_found");
    }

    [Fact]
    public async Task Given_TwoEstablishments_When_ReadingTheAgendaResources_Then_EachRoleSeesItsScopeAndNothingOfTheOtherEstablishment()
    {
        var professional = Guid.NewGuid();
        var cabinet = await _database.SeedEstablishmentAsync(professional);
        var clinic = await _database.SeedEstablishmentAsync(Guid.NewGuid());

        var secretary = await _client.SendAsAsync(AgendaIdentity.Secretary(cabinet.EstablishmentId), HttpMethod.Get, "/api/v1/agenda/resources");
        secretary.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await secretary.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("sites").EnumerateArray().Select(s => s.GetProperty("id").GetGuid()).ShouldBe([cabinet.SiteId]);
        body.GetProperty("practitioners").EnumerateArray().Select(p => p.GetProperty("professionalId").GetGuid()).ShouldBe([professional]);
        body.GetProperty("acts").EnumerateArray().Select(a => a.GetProperty("id").GetGuid()).ShouldBe([cabinet.Act30Id, cabinet.Act45Id], ignoreOrder: true);
        body.GetRawText().ShouldNotContain(clinic.SiteId.ToString());

        var own = await _client.SendAsAsync(AgendaIdentity.Practitioner(professional, cabinet.EstablishmentId), HttpMethod.Get, "/api/v1/agenda/resources");
        (await own.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("practitioners").GetArrayLength().ShouldBe(1);
        (await _client.SendAsAsync(AgendaIdentity.Reception(cabinet.EstablishmentId), HttpMethod.Get, "/api/v1/agenda/resources")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await _client.SendAsAsync(new AgendaIdentity("kc-replacement", professional, cabinet.EstablishmentId, "replacement"), HttpMethod.Get, "/api/v1/agenda/resources")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var otherEstablishmentsPractitioner = await _client.SendAsAsync(AgendaIdentity.Secretary(clinic.EstablishmentId), HttpMethod.Get, $"/api/v1/agenda/resources?professionalId={professional}");
        otherEstablishmentsPractitioner.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _client.SendAsAsync(AgendaIdentity.Secretary(cabinet.EstablishmentId), HttpMethod.Get, "/api/v1/agenda/resources?professionalId=nope")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _client.SendAsAsync(null, HttpMethod.Get, "/api/v1/agenda/resources")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private async Task<JsonElement> SlotsAsync(SeededAgendaEstablishment e, Guid actId, DateTime from, DateTime to, Guid? professional = null)
    {
        var url = $"/api/v1/slots?professionalId={professional ?? e.ProfessionalId}&actId={actId}&from={Uri.EscapeDataString(from.ToString("O"))}&to={Uri.EscapeDataString(to.ToString("O"))}";
        var response = await _client.SendAsAsync(null, HttpMethod.Get, url);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static DateTime NextMonday() => DateTime.UtcNow.Date.AddDays(((int)DayOfWeek.Monday - (int)DateTime.UtcNow.DayOfWeek + 7) % 7 + 7);

    [Fact]
    public async Task Given_ARuleWithTwoActs_When_ListingPublicSlots_Then_DurationsFollowTheActAndNonOnlineRulesGiveNothing()
    {
        var e = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        var me = AgendaIdentity.Practitioner(e.ProfessionalId, e.EstablishmentId);
        (await CreateRuleAsync(e, Rule(e, 1, "08:00", "12:00"))).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await CreateRuleAsync(e, Rule(e, 2, "08:00", "12:00", online: false))).StatusCode.ShouldBe(HttpStatusCode.Created);
        var monday = NextMonday();

        var slots30 = await SlotsAsync(e, e.Act30Id, monday, monday.AddDays(1));
        slots30.GetArrayLength().ShouldBe(8);
        slots30.EnumerateArray().Select(s => (s.GetProperty("end").GetDateTime() - s.GetProperty("start").GetDateTime()).TotalMinutes).ShouldAllBe(m => m == 30);
        slots30[0].GetProperty("state").GetString().ShouldBe("free");
        slots30[0].GetProperty("actId").GetGuid().ShouldBe(e.Act30Id);

        var slots45 = await SlotsAsync(e, e.Act45Id, monday, monday.AddDays(1));
        slots45.GetArrayLength().ShouldBe(5);
        slots45.EnumerateArray().Select(s => (s.GetProperty("end").GetDateTime() - s.GetProperty("start").GetDateTime()).TotalMinutes).ShouldAllBe(m => m == 45);

        (await SlotsAsync(e, e.Act30Id, monday.AddDays(1), monday.AddDays(2))).GetArrayLength().ShouldBe(0);
        (await SlotsAsync(e, Guid.NewGuid(), monday, monday.AddDays(1))).GetArrayLength().ShouldBe(0);
        (await SlotsAsync(e, e.Act30Id, monday, monday.AddDays(1), professional: Guid.NewGuid())).GetArrayLength().ShouldBe(0);

        // La plage non réservable en ligne reste visible dans la liste des plages (agenda).
        var rules = await (await _client.SendAsAsync(me, HttpMethod.Get, "/api/v1/availability-rules")).Content.ReadFromJsonAsync<JsonElement>();
        rules.EnumerateArray().Count(r => !r.GetProperty("onlineBooking").GetBoolean()).ShouldBe(1);
    }

    [Fact]
    public async Task Given_NoticeAndHorizon_When_ListingSlots_Then_TheNoticeAndTheHorizonCutTheSlots()
    {
        // Délai de 2 heures : aucun créneau dans l'heure qui vient ; délai de 0 : il y en a un ; horizon de 1 jour : rien dans 10 jours.
        var withNotice = await _database.SeedEstablishmentAsync(Guid.NewGuid(), noticeHours: 2, horizonDays: 1);
        var noNotice = await _database.SeedEstablishmentAsync(Guid.NewGuid(), noticeHours: 0, horizonDays: 60);
        foreach (var e in new[] { withNotice, noNotice })
            for (var day = 1; day <= 7; day++)
                (await CreateRuleAsync(e, Rule(e, day, "00:00", "23:30"))).StatusCode.ShouldBe(HttpStatusCode.Created);

        var now = DateTime.UtcNow;
        (await SlotsAsync(withNotice, withNotice.Act30Id, now, now.AddHours(1))).GetArrayLength().ShouldBe(0);
        (await SlotsAsync(noNotice, noNotice.Act30Id, now, now.AddHours(1))).GetArrayLength().ShouldBeGreaterThan(0);
        (await SlotsAsync(withNotice, withNotice.Act30Id, now.AddDays(10), now.AddDays(11))).GetArrayLength().ShouldBe(0);
        (await SlotsAsync(noNotice, noNotice.Act30Id, now.AddDays(10), now.AddDays(11))).GetArrayLength().ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Given_AbusiveSlotQueries_When_Listing_Then_400InvalidSlotQuery()
    {
        var id = Guid.NewGuid();
        foreach (var url in new[]
                 {
                     "/api/v1/slots",
                     $"/api/v1/slots?professionalId={id}",
                     $"/api/v1/slots?professionalId=not-a-guid&actId={id}",
                     $"/api/v1/slots?professionalId={id}&actId={id}&from=2027-01-10T00:00:00Z&to=2027-01-05T00:00:00Z",
                     $"/api/v1/slots?professionalId={id}&actId={id}&from=2027-01-01T00:00:00Z&to=2027-03-01T00:00:00Z"
                 })
        {
            var response = await _client.SendAsAsync(null, HttpMethod.Get, url);
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, url);
            (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("appointment.invalid_slot_query");
        }
    }

    [Fact]
    public async Task Given_APeriodBookedInAnotherEstablishment_When_ListingSlots_Then_TheOverlappingSlotsAreRemoved()
    {
        var professional = Guid.NewGuid();
        var cabinet = await _database.SeedEstablishmentAsync(professional);
        var clinic = await _database.SeedEstablishmentAsync(professional);
        (await CreateRuleAsync(cabinet, Rule(cabinet, 1, "08:00", "12:00"))).StatusCode.ShouldBe(HttpStatusCode.Created);
        var monday = NextMonday();
        var accessor = new EstablishmentContext();
        await using (var context = _database.NewAppContext(accessor))
        using (accessor.Use(clinic.EstablishmentId))
        {
            context.Slots.Add(OccupiedSlot.CreateAppointmentPeriod(clinic.EstablishmentId, professional, clinic.SiteId, monday.AddHours(9), monday.AddHours(10), OccupiedSlot.BookedState));
            await context.SaveChangesAsync();
        }

        var slots = await SlotsAsync(cabinet, cabinet.Act30Id, monday, monday.AddDays(1));

        slots.GetArrayLength().ShouldBe(6);
        slots.EnumerateArray().Select(s => s.GetProperty("start").GetDateTime().Hour).ShouldNotContain(9);
    }

    [Fact]
    public async Task Given_Blocks_When_BlockingAndUnblocking_Then_SlotsDisappearAndComeBack()
    {
        var e = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        var me = AgendaIdentity.Practitioner(e.ProfessionalId, e.EstablishmentId);
        (await CreateRuleAsync(e, Rule(e, 1, "08:00", "12:00"))).StatusCode.ShouldBe(HttpStatusCode.Created);
        var monday = NextMonday();

        var block = await _client.SendAsAsync(me, HttpMethod.Post, "/api/v1/slots/block", new { professionalId = e.ProfessionalId, from = monday.AddHours(8), to = monday.AddHours(10), reason = "Formation" }, idempotent: true);
        block.StatusCode.ShouldBe(HttpStatusCode.Created);
        var blockId = (await block.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await SlotsAsync(e, e.Act30Id, monday, monday.AddDays(1))).GetArrayLength().ShouldBe(4);

        var overlap = await _client.SendAsAsync(me, HttpMethod.Post, "/api/v1/slots/block", new { professionalId = e.ProfessionalId, from = monday.AddHours(9), to = monday.AddHours(11) }, idempotent: true);
        overlap.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await overlap.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("appointment.block_overlap");

        (await _client.SendAsAsync(me, HttpMethod.Delete, $"/api/v1/slots/block/{blockId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SlotsAsync(e, e.Act30Id, monday, monday.AddDays(1))).GetArrayLength().ShouldBe(8);
        (await _client.SendAsAsync(me, HttpMethod.Delete, $"/api/v1/slots/block/{blockId}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Given_TwoBookedPeriods_When_Blocking_Then_RefusedWithTheListOfAppointments_AndTheBlockOfAnotherEstablishmentIsRefused()
    {
        var professional = Guid.NewGuid();
        var cabinet = await _database.SeedEstablishmentAsync(professional);
        var clinic = await _database.SeedEstablishmentAsync(professional);
        var monday = NextMonday();
        var accessor = new EstablishmentContext();
        await using (var context = _database.NewAppContext(accessor))
        using (accessor.Use(cabinet.EstablishmentId))
        {
            context.Slots.Add(OccupiedSlot.CreateAppointmentPeriod(cabinet.EstablishmentId, professional, cabinet.SiteId, monday.AddHours(9), monday.AddHours(9.5), OccupiedSlot.BookedState));
            context.Slots.Add(OccupiedSlot.CreateAppointmentPeriod(cabinet.EstablishmentId, professional, cabinet.SiteId, monday.AddHours(10), monday.AddHours(10.5), OccupiedSlot.HeldState));
            context.Slots.Add(OccupiedSlot.CreateBlock(cabinet.EstablishmentId, professional, monday.AddHours(14), monday.AddHours(16), null).Value);
            await context.SaveChangesAsync();
        }

        var me = AgendaIdentity.Practitioner(professional, cabinet.EstablishmentId);
        var refused = await _client.SendAsAsync(me, HttpMethod.Post, "/api/v1/slots/block", new { professionalId = professional, from = monday.AddHours(8), to = monday.AddHours(12) }, idempotent: true);
        refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await refused.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("code").GetString().ShouldBe("appointment.block_has_appointments");
        problem.GetProperty("appointments").GetArrayLength().ShouldBe(2);

        // Blocage de la clinique qui recoupe le blocage du cabinet : refusé par la contrainte d'exclusion malgré la RLS.
        var other = await _client.SendAsAsync(AgendaIdentity.Practitioner(professional, clinic.EstablishmentId), HttpMethod.Post, "/api/v1/slots/block",
            new { professionalId = professional, from = monday.AddHours(15), to = monday.AddHours(17) }, idempotent: true);
        other.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await other.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("appointment.block_overlap");
    }

    // CT-15-019 (créneaux, D14) : le calcul des créneaux d'un praticien sur 7 jours reste sous 100 ms côté service (mesure consignée dans la note ; seuil large pour la CI).
    [Fact]
    public async Task Given_APractitionerWithRulesOnTwoSites_When_ComputingSevenDaysOfSlots_Then_TheMedianTimeIsMeasured()
    {
        var professional = Guid.NewGuid();
        var a = await _database.SeedEstablishmentAsync(professional);
        var b = await _database.SeedEstablishmentAsync(professional);
        for (var day = 1; day <= 5; day++)
        {
            (await CreateRuleAsync(a, Rule(a, day, "08:00", "12:00"))).StatusCode.ShouldBe(HttpStatusCode.Created);
            (await CreateRuleAsync(a, Rule(a, day, "14:00", "18:00"))).StatusCode.ShouldBe(HttpStatusCode.Created);
            (await CreateRuleAsync(b, Rule(b, day, "18:00", "20:00"))).StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        var accessor = new EstablishmentContext();
        await using (var context = _database.NewAppContext(accessor))
        using (accessor.Use(a.EstablishmentId))
        {
            for (var i = 0; i < 40; i++)
                context.Slots.Add(OccupiedSlot.CreateAppointmentPeriod(a.EstablishmentId, professional, a.SiteId, DateTime.UtcNow.Date.AddDays(1 + i % 7).AddHours(8 + i / 7 * 0.5), DateTime.UtcNow.Date.AddDays(1 + i % 7).AddHours(8.25 + i / 7 * 0.5), OccupiedSlot.BookedState));
            await context.SaveChangesAsync();
        }

        var from = DateTime.UtcNow.Date.AddDays(1);
        await SlotsAsync(a, a.Act30Id, from, from.AddDays(7)); // échauffement
        var timings = new List<long>();
        for (var i = 0; i < 15; i++)
        {
            var watch = Stopwatch.StartNew();
            var slots = await SlotsAsync(a, a.Act30Id, from, from.AddDays(7));
            watch.Stop();
            slots.GetArrayLength().ShouldBeGreaterThan(0);
            timings.Add(watch.ElapsedMilliseconds);
        }

        timings.Sort();
        Console.WriteLine($"CT-15-019 slots (7 days, 2 establishments, 15 runs, HTTP included): median {timings[timings.Count / 2]} ms, max {timings[^1]} ms");
        timings[timings.Count / 2].ShouldBeLessThan(250, "D14 targets 100 ms of service time; the bound includes the in-process HTTP hop.");
    }

    [Fact]
    public async Task Given_ARevokedMembershipInOneEstablishment_When_CreatingTheSameHoursInAnother_Then_AcceptedAndTheOtherEstablishmentIsUntouched()
    {
        var professional = Guid.NewGuid();
        var cabinet = await _database.SeedEstablishmentAsync(professional);
        var clinic = await _database.SeedEstablishmentAsync(professional);
        (await CreateRuleAsync(cabinet, Rule(cabinet, 1, "08:00", "12:00"))).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await CreateRuleAsync(clinic, Rule(clinic, 2, "08:00", "12:00"))).StatusCode.ShouldBe(HttpStatusCode.Created);
        var monday = DateTime.UtcNow.Date.AddDays(14);
        var block = await _client.SendAsAsync(
            AgendaIdentity.Practitioner(professional, cabinet.EstablishmentId), HttpMethod.Post, "/api/v1/slots/block",
            new { professionalId = professional, from = monday.AddHours(13), to = monday.AddHours(15), reason = "x" }, idempotent: true);
        block.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await CreateRuleAsync(clinic, Rule(clinic, 1, "09:00", "10:00"))).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        await RevokeAsync(cabinet, professional);

        (await CreateRuleAsync(clinic, Rule(clinic, 1, "09:00", "10:00"))).StatusCode.ShouldBe(HttpStatusCode.Created);
        var cabinetRules = await _client.SendAsAsync(AgendaIdentity.Secretary(cabinet.EstablishmentId), HttpMethod.Get, $"/api/v1/availability-rules");
        (await cabinetRules.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength().ShouldBe(0);
        var agenda = await _client.SendAsAsync(
            AgendaIdentity.Secretary(cabinet.EstablishmentId), HttpMethod.Get,
            $"/api/v1/agenda?from={Uri.EscapeDataString(monday.ToString("O"))}&to={Uri.EscapeDataString(monday.AddDays(1).ToString("O"))}");
        agenda.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await agenda.Content.ReadAsStringAsync()).ShouldNotContain(professional.ToString());
        var clinicRules = await _client.SendAsAsync(AgendaIdentity.Secretary(clinic.EstablishmentId), HttpMethod.Get, $"/api/v1/availability-rules");
        (await clinicRules.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength().ShouldBe(2);
    }

    [Fact]
    public async Task Given_NoIdempotencyKey_When_CreatingARuleOrABlock_Then_400()
    {
        var professional = Guid.NewGuid();
        var e = await _database.SeedEstablishmentAsync(professional);
        var me = AgendaIdentity.Practitioner(professional, e.EstablishmentId);

        var rule = await _client.SendAsAsync(me, HttpMethod.Post, "/api/v1/availability-rules", Rule(e, 1, "08:00", "12:00"));
        var block = await _client.SendAsAsync(me, HttpMethod.Post, "/api/v1/slots/block", new { professionalId = professional, from = DateTime.UtcNow.AddDays(9), to = DateTime.UtcNow.AddDays(10) });

        foreach (var response in new[] { rule, block })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("idempotency.key_required");
        }
    }

    [Fact]
    public async Task Given_AReasonOf501Characters_When_Blocking_Then_400InvalidBlock()
    {
        var professional = Guid.NewGuid();
        var e = await _database.SeedEstablishmentAsync(professional);
        var from = DateTime.UtcNow.Date.AddDays(20);

        var response = await _client.SendAsAsync(
            AgendaIdentity.Practitioner(professional, e.EstablishmentId), HttpMethod.Post, "/api/v1/slots/block",
            new { professionalId = professional, from, to = from.AddHours(2), reason = new string('x', 501) }, idempotent: true);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("appointment.invalid_block");
    }

    private async Task RevokeAsync(SeededAgendaEstablishment establishment, Guid professional)
    {
        var accessor = new EstablishmentContext();
        Guid membershipId;
        await using (var context = _database.NewAppContext(accessor))
        using (accessor.Use(establishment.EstablishmentId))
            membershipId = (await context.EstablishmentPractitioners.SingleAsync(m => m.ProfessionalId == professional)).Id;

        await using var scope = _factory.Services.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<IIntegrationEventHandler<MembershipChangedIntegrationEvent>>();
        await handler.HandleAsync(new MembershipChangedIntegrationEvent
        {
            MembershipId = membershipId,
            ProfessionalId = professional,
            Roles = ["practitioner"],
            Status = "revoked",
            EstablishmentId = establishment.EstablishmentId,
            OccurredOn = DateTime.UtcNow.AddMinutes(5)
        });
    }
}
