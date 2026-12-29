using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Infrastructure.Persistence;
using Healthy.Appointment.IntegrationTests.Infrastructure;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.Testing.Containers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Shouldly;

namespace Healthy.Appointment.IntegrationTests.Agenda;

/// <summary>
/// Agenda et prochaine disponibilité par l'API réelle sur PostgreSQL (itération 15, Task 6) : droits de <c>getAgenda</c> (CT-15-009, 015), isolation par établissement,
/// <c>appointment.slots-changed</c> écrit dans l'outbox seulement au changement de valeur (CT-15-012), tâche horaire sous <c>FOR UPDATE SKIP LOCKED</c>, mesure de l'agenda et
/// <c>EXPLAIN</c> des requêtes de périodes occupées (CT-15-019, D14).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class AgendaReadAndAvailabilityTests(PostgreSqlFixture postgres) : IAsyncLifetime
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

    /// <summary>Premier lundi à venir (dans 1 à 7 jours) : le créneau de 08:00 est toujours après le délai minimal de 2 heures et dans l'horizon.</summary>
    private static DateTime NextMonday()
    {
        var days = ((int)DayOfWeek.Monday - (int)DateTime.UtcNow.DayOfWeek + 7) % 7;
        return DateTime.UtcNow.Date.AddDays(days == 0 ? 7 : days);
    }

    /// <summary>
    /// Jour des plages dont la prochaine disponibilité est vérifiée : dans 3 jours, donc jamais aujourd'hui (le calcul part de l'instant courant et le résultat dépendrait de l'heure).
    /// </summary>
    private static DateTime TargetDay() => DateTime.UtcNow.Date.AddDays(3);

    /// <summary>Jour ISO, 1 (lundi) à 7 (dimanche).</summary>
    private static int IsoWeekday(DateTime day) => day.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)day.DayOfWeek;

    private static string Iso(DateTime value) => Uri.EscapeDataString(value.ToString("O"));

    private static object Rule(SeededAgendaEstablishment e, int weekday, string start, string end, Guid? professional = null) => new
    {
        professionalId = professional ?? e.ProfessionalId,
        siteId = e.SiteId,
        weekday,
        startTime = start,
        endTime = end,
        actIds = new[] { e.Act30Id, e.Act45Id },
        onlineBooking = true
    };

    private Task<HttpResponseMessage> CreateRuleAsync(SeededAgendaEstablishment e, object body, AgendaIdentity? identity = null) =>
        _client.SendAsAsync(identity ?? AgendaIdentity.Practitioner(e.ProfessionalId, e.EstablishmentId), HttpMethod.Post, "/api/v1/availability-rules", body, idempotent: true);

    private Task<HttpResponseMessage> AgendaAsync(AgendaIdentity? identity, DateTime from, DateTime to, Guid[]? professionals = null, Guid? site = null)
    {
        var url = $"/api/v1/agenda?from={Iso(from)}&to={Iso(to)}";
        if (professionals is not null)
            url += $"&professionalIds={string.Join(",", professionals)}";
        if (site is not null)
            url += $"&siteId={site}";
        return _client.SendAsAsync(identity, HttpMethod.Get, url);
    }

    private async Task<Guid> AddPractitionerAsync(SeededAgendaEstablishment e)
    {
        var colleague = Guid.NewGuid();
        var accessor = new EstablishmentContext();
        await using var context = _database.NewAppContext(accessor);
        using (accessor.Use(e.EstablishmentId))
        {
            context.EstablishmentPractitioners.Add(AgendaPractitioner.Create(Guid.NewGuid(), e.EstablishmentId, colleague, ["practitioner"], "active", DateTime.UtcNow));
            context.AvailabilityRules.Add(AvailabilityRule.Create(e.EstablishmentId, colleague, e.SiteId, 2, new TimeOnly(14, 0), new TimeOnly(18, 0), [e.Act30Id], true, null, null).Value);
            await context.SaveChangesAsync();
        }

        return colleague;
    }

    private async Task<List<SlotsChangedIntegrationEvent>> SlotsChangedAsync(Guid professionalId)
    {
        await using var connection = await AgendaDatabase.OpenAsync(_database.AdminConnectionString);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT \"PayloadJson\" FROM \"OutboxMessages\" WHERE \"RoutingKey\" = 'appointment.slots-changed' ORDER BY \"CreatedAtUtc\", \"Id\"";
        var events = new List<SlotsChangedIntegrationEvent>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var payload = JsonSerializer.Deserialize<SlotsChangedIntegrationEvent>(reader.GetString(0), IntegrationEventJson.Options)!;
            if (payload.ProfessionalId == professionalId)
                events.Add(payload);
        }

        return events;
    }

    // CT-15-009, CT-15-015 : matrice des droits de getAgenda (POL-153, own-agenda).
    [Fact]
    public async Task Given_TheRoles_When_ReadingTheAgenda_Then_RightsFollowPol153AndOwnAgenda()
    {
        var professional = Guid.NewGuid();
        var e = await _database.SeedEstablishmentAsync(professional);
        var outsider = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        var colleague = await AddPractitionerAsync(e);
        (await CreateRuleAsync(e, Rule(e, 1, "08:00", "12:00"))).StatusCode.ShouldBe(HttpStatusCode.Created);
        var monday = NextMonday();
        var week = (From: monday, To: monday.AddDays(7));

        var own = await AgendaAsync(AgendaIdentity.Practitioner(professional, e.EstablishmentId), week.From, week.To);
        own.StatusCode.ShouldBe(HttpStatusCode.OK);
        var ownBody = await own.Content.ReadFromJsonAsync<JsonElement>();
        ownBody.GetProperty("availability").GetArrayLength().ShouldBe(1);
        ownBody.GetProperty("availability")[0].GetProperty("onlineBooking").GetBoolean().ShouldBeTrue();
        ownBody.GetProperty("blocks").GetArrayLength().ShouldBe(0);
        ownBody.GetProperty("appointments").GetArrayLength().ShouldBe(0);

        var colleagueAsked = await AgendaAsync(AgendaIdentity.Practitioner(professional, e.EstablishmentId), week.From, week.To, [colleague]);
        colleagueAsked.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await colleagueAsked.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("appointment.agenda_not_allowed");

        var foreign = await AgendaAsync(AgendaIdentity.Practitioner(professional, e.EstablishmentId), week.From, week.To, [outsider.ProfessionalId]);
        foreign.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await foreign.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("appointment.professional_not_found");

        foreach (var identity in new[] { AgendaIdentity.Secretary(e.EstablishmentId), AgendaIdentity.Reception(e.EstablishmentId), AgendaIdentity.Admin(e.EstablishmentId) })
        {
            var all = await AgendaAsync(identity, week.From, week.To);
            all.StatusCode.ShouldBe(HttpStatusCode.OK, identity.Roles[0]);
            (await all.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("availability").EnumerateArray()
                .Select(a => a.GetProperty("professionalId").GetGuid()).Distinct().Count().ShouldBe(2, identity.Roles[0]);
        }

        var secretaryOne = await AgendaAsync(AgendaIdentity.Secretary(e.EstablishmentId), week.From, week.To, [professional]);
        (await secretaryOne.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("availability").GetArrayLength().ShouldBe(1);
        (await AgendaAsync(AgendaIdentity.Secretary(e.EstablishmentId), week.From, week.To, [outsider.ProfessionalId])).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var replacement = new AgendaIdentity("kc-replacement", professional, e.EstablishmentId, "replacement");
        (await AgendaAsync(replacement, week.From, week.To)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await AgendaAsync(replacement, week.From, week.To, [colleague])).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        (await AgendaAsync(null, week.From, week.To)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await AgendaAsync(new AgendaIdentity("kc-billing", professional, e.EstablishmentId, "billing"), week.From, week.To)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Given_AbusiveAgendaQueries_When_Reading_Then_400InvalidAgendaQueryAndFortyTwoDaysAreAccepted()
    {
        var e = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        var me = AgendaIdentity.Practitioner(e.ProfessionalId, e.EstablishmentId);
        var monday = NextMonday();

        foreach (var url in new[]
                 {
                     "/api/v1/agenda",
                     $"/api/v1/agenda?from={Iso(monday)}",
                     $"/api/v1/agenda?to={Iso(monday)}",
                     $"/api/v1/agenda?from={Iso(monday.AddDays(7))}&to={Iso(monday)}",
                     $"/api/v1/agenda?from={Iso(monday)}&to={Iso(monday.AddDays(43))}",
                     $"/api/v1/agenda?from={Iso(monday)}&to={Iso(monday.AddDays(7))}&professionalIds=not-a-guid",
                     $"/api/v1/agenda?from=yesterday&to=tomorrow"
                 })
        {
            var response = await _client.SendAsAsync(me, HttpMethod.Get, url);
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, url);
            (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("appointment.invalid_agenda_query", url);
        }

        (await AgendaAsync(me, monday, monday.AddDays(42))).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    // CT-15-011 : la lecture de l'agenda est bornée à l'établissement actif (RLS), même pour un praticien membre de deux établissements.
    [Fact]
    public async Task Given_APractitionerInTwoEstablishments_When_ReadingTheAgendaOfEach_Then_NothingOfTheOtherIsRevealed()
    {
        var professional = Guid.NewGuid();
        var a = await _database.SeedEstablishmentAsync(professional);
        var b = await _database.SeedEstablishmentAsync(professional);
        (await CreateRuleAsync(a, Rule(a, 1, "08:00", "12:00"))).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await CreateRuleAsync(b, Rule(b, 2, "14:00", "18:00"))).StatusCode.ShouldBe(HttpStatusCode.Created);
        var monday = NextMonday();
        var accessor = new EstablishmentContext();
        await using (var context = _database.NewAppContext(accessor))
        using (accessor.Use(b.EstablishmentId))
        {
            context.Slots.Add(OccupiedSlot.CreateBlock(b.EstablishmentId, professional, monday.AddDays(3).AddHours(8), monday.AddDays(3).AddHours(9), "Interne").Value);
            await context.SaveChangesAsync();
        }

        var inA = await (await AgendaAsync(AgendaIdentity.Practitioner(professional, a.EstablishmentId), monday, monday.AddDays(7))).Content.ReadFromJsonAsync<JsonElement>();
        var inB = await (await AgendaAsync(AgendaIdentity.Practitioner(professional, b.EstablishmentId), monday, monday.AddDays(7))).Content.ReadFromJsonAsync<JsonElement>();

        inA.GetProperty("availability").EnumerateArray().Select(x => x.GetProperty("siteId").GetGuid()).ShouldBe([a.SiteId]);
        inA.GetProperty("blocks").GetArrayLength().ShouldBe(0);
        inB.GetProperty("availability").EnumerateArray().Select(x => x.GetProperty("siteId").GetGuid()).ShouldBe([b.SiteId]);
        inB.GetProperty("blocks").GetArrayLength().ShouldBe(1);
        inB.GetProperty("blocks")[0].GetProperty("reason").GetString().ShouldBe("Interne");
    }

    // CT-15-012 : l'événement est écrit dans l'outbox, dans la transaction de l'écriture, seulement quand la valeur change.
    [Fact]
    public async Task Given_RuleAndBlockChanges_When_Writing_Then_SlotsChangedIsInTheOutboxOnlyWhenTheValueChanges()
    {
        var professional = Guid.NewGuid();
        var e = await _database.SeedEstablishmentAsync(professional);
        var me = AgendaIdentity.Practitioner(professional, e.EstablishmentId);
        var day = TargetDay();

        (await SlotsChangedAsync(professional)).ShouldBeEmpty();

        var morningRule = await CreateRuleAsync(e, Rule(e, IsoWeekday(day), "08:00", "12:00"));
        morningRule.StatusCode.ShouldBe(HttpStatusCode.Created);
        var events = await SlotsChangedAsync(professional);
        events.Count.ShouldBe(1);
        events[0].NextAvailableAt.ShouldBe(day.AddHours(8));
        events[0].SiteId.ShouldBe(e.SiteId);
        events[0].EstablishmentId.ShouldBe(e.EstablishmentId);

        // Une plage plus tardive le même jour ne change pas la première disponibilité : aucun nouvel événement.
        var afternoonRule = await CreateRuleAsync(e, Rule(e, IsoWeekday(day), "14:00", "17:00"));
        afternoonRule.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await SlotsChangedAsync(professional)).Count.ShouldBe(1);

        var block = await _client.SendAsAsync(me, HttpMethod.Post, "/api/v1/slots/block", new { professionalId = professional, from = day.AddHours(8), to = day.AddHours(10) }, idempotent: true);
        block.StatusCode.ShouldBe(HttpStatusCode.Created);
        var afterBlock = await SlotsChangedAsync(professional);
        afterBlock.Count.ShouldBe(2);
        afterBlock[1].NextAvailableAt.ShouldBe(day.AddHours(10));

        var blockId = (await block.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await _client.SendAsAsync(me, HttpMethod.Delete, $"/api/v1/slots/block/{blockId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var afterUnblock = await SlotsChangedAsync(professional);
        afterUnblock.Count.ShouldBe(3);
        afterUnblock[2].NextAvailableAt.ShouldBe(day.AddHours(8));

        var afternoonId = (await afternoonRule.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var morningId = (await morningRule.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await _client.SendAsAsync(me, HttpMethod.Delete, $"/api/v1/availability-rules/{afternoonId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SlotsChangedAsync(professional)).Count.ShouldBe(3);
        (await _client.SendAsAsync(me, HttpMethod.Delete, $"/api/v1/availability-rules/{morningId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var last = await SlotsChangedAsync(professional);
        last.Count.ShouldBe(4);
        last[3].NextAvailableAt.ShouldBeNull();

        // Une plage refusée (chevauchement) n'écrit rien.
        (await CreateRuleAsync(e, Rule(e, 3, "08:00", "12:00"))).StatusCode.ShouldBe(HttpStatusCode.Created);
        var beforeConflict = (await SlotsChangedAsync(professional)).Count;
        (await CreateRuleAsync(e, Rule(e, 3, "09:00", "10:00"))).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await SlotsChangedAsync(professional)).Count.ShouldBe(beforeConflict);
    }

    private NextAvailabilityHostedService NewRunner() => new(
        _factory.Services.GetRequiredService<IServiceScopeFactory>(),
        _factory.Services.GetRequiredService<IEstablishmentContextAccessor>(),
        TimeProvider.System,
        NullLogger<NextAvailabilityHostedService>.Instance);

    private async Task ExecuteAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = await AgendaDatabase.OpenAsync(_database.AdminConnectionString);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        await command.ExecuteNonQueryAsync();
    }

    // CT-15-012 (passage du temps) : la tâche horaire corrige une valeur devenue fausse, ne publie rien si elle est juste, et ignore un praticien verrouillé (SKIP LOCKED).
    [Fact]
    public async Task Given_AStaleStoredValue_When_TheHourlyTaskRuns_Then_ItIsCorrectedOnceAndALockedProfessionalIsSkipped()
    {
        var professional = Guid.NewGuid();
        var e = await _database.SeedEstablishmentAsync(professional);
        var day = TargetDay();
        (await CreateRuleAsync(e, Rule(e, IsoWeekday(day), "08:00", "12:00"))).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await SlotsChangedAsync(professional)).Count.ShouldBe(1);
        var runner = NewRunner();

        // Rien n'a changé : le recalcul ne publie rien.
        (await runner.RunOnceAsync(CancellationToken.None)).ShouldBe(1);
        (await SlotsChangedAsync(professional)).Count.ShouldBe(1);

        // Valeur stockée devenue fausse (créneau passé) : la tâche la corrige et publie une fois.
        await ExecuteAsync("UPDATE \"NextAvailabilities\" SET \"NextAvailableAt\" = now() - interval '1 day' WHERE \"ProfessionalId\" = @p", ("p", professional));
        await using (var holder = await AgendaDatabase.OpenAsync(_database.AdminConnectionString))
        {
            // Une autre instance tient la ligne : le praticien est ignoré, rien n'est publié.
            await using var transaction = await holder.BeginTransactionAsync();
            await using (var lockCommand = holder.CreateCommand())
            {
                lockCommand.Transaction = transaction;
                lockCommand.CommandText = "SELECT \"Id\" FROM \"NextAvailabilities\" WHERE \"ProfessionalId\" = @p FOR UPDATE";
                lockCommand.Parameters.AddWithValue("p", professional);
                await lockCommand.ExecuteScalarAsync();
            }

            (await runner.RunOnceAsync(CancellationToken.None)).ShouldBe(0);
            (await SlotsChangedAsync(professional)).Count.ShouldBe(1);
            await transaction.RollbackAsync();
        }

        (await runner.RunOnceAsync(CancellationToken.None)).ShouldBe(1);
        var events = await SlotsChangedAsync(professional);
        events.Count.ShouldBe(2);
        events[1].NextAvailableAt.ShouldBe(day.AddHours(8));
        (await runner.RunOnceAsync(CancellationToken.None)).ShouldBe(1);
        (await SlotsChangedAsync(professional)).Count.ShouldBe(2);
    }

    [Fact]
    public async Task Given_ValueNullInTheStore_When_ARuleAppearsWithoutAnyEvent_Then_TheHourlyTaskPublishesTheNewValue()
    {
        var professional = Guid.NewGuid();
        var e = await _database.SeedEstablishmentAsync(professional);
        var day = TargetDay();
        var accessor = new EstablishmentContext();
        await using (var context = _database.NewAppContext(accessor))
        using (accessor.Use(e.EstablishmentId))
        {
            // Plage posée hors API (aucun événement) : la tâche horaire est le filet de sécurité.
            context.AvailabilityRules.Add(AvailabilityRule.Create(e.EstablishmentId, professional, e.SiteId, IsoWeekday(day), new TimeOnly(8, 0), new TimeOnly(12, 0), [e.Act30Id], true, null, null).Value);
            await context.SaveChangesAsync();
        }

        (await NewRunner().RunOnceAsync(CancellationToken.None)).ShouldBe(1);

        var events = await SlotsChangedAsync(professional);
        events.Single().NextAvailableAt.ShouldBe(day.AddHours(8));
    }

    // REV-15-003 : la dernière plage a disparu et le recalcul n'a pas eu lieu (valeur non nulle restée stockée) : la tâche horaire reprend le praticien et publie une valeur nulle.
    [Fact]
    public async Task Given_AStoredValueWithoutAnyRule_When_TheHourlyTaskRuns_Then_NullIsPublished()
    {
        var professional = Guid.NewGuid();
        var colleague = Guid.NewGuid();
        var e = await _database.SeedEstablishmentAsync(professional);
        (await CreateRuleAsync(e, Rule(e, 1, "08:00", "12:00"))).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await SlotsChangedAsync(professional)).Single().NextAvailableAt.ShouldNotBeNull();
        var accessor = new EstablishmentContext();
        await using (var context = _database.NewAppContext(accessor))
        using (accessor.Use(e.EstablishmentId))
        {
            // Un collègue garde une plage (l'établissement reste connu de la vue) ; la plage du praticien est retirée sans aucun événement.
            context.AvailabilityRules.Add(AvailabilityRule.Create(e.EstablishmentId, colleague, e.SiteId, 2, new TimeOnly(8, 0), new TimeOnly(12, 0), [e.Act30Id], true, null, null).Value);
            context.AvailabilityRules.RemoveRange(context.AvailabilityRules.Where(r => r.ProfessionalId == professional));
            await context.SaveChangesAsync();
        }

        await NewRunner().RunOnceAsync(CancellationToken.None);

        var events = await SlotsChangedAsync(professional);
        events.Count.ShouldBe(2);
        events[1].NextAvailableAt.ShouldBeNull();
    }

    // CT-15-019 (agenda, D14) : 10 praticiens, un mois, 20 000 périodes occupées ; médiane imprimée ; EXPLAIN des requêtes de périodes occupées imprimés pour la note.
    [Fact]
    public async Task Given_TenPractitioners_When_ReadingAMonthOfAgenda_Then_TheMedianTimeIsMeasuredAndTheOccupiedPeriodQueriesAreExplained()
    {
        var first = Guid.NewGuid();
        var e = await _database.SeedEstablishmentAsync(first);
        var professionals = new List<Guid> { first };
        var accessor = new EstablishmentContext();
        await using (var context = _database.NewAppContext(accessor))
        using (accessor.Use(e.EstablishmentId))
        {
            for (var i = 1; i < 10; i++)
            {
                var id = Guid.NewGuid();
                professionals.Add(id);
                context.EstablishmentPractitioners.Add(AgendaPractitioner.Create(Guid.NewGuid(), e.EstablishmentId, id, ["practitioner"], "active", DateTime.UtcNow));
            }

            foreach (var id in professionals)
            {
                for (var day = 1; day <= 5; day++)
                {
                    context.AvailabilityRules.Add(AvailabilityRule.Create(e.EstablishmentId, id, e.SiteId, day, new TimeOnly(8, 0), new TimeOnly(12, 0), [e.Act30Id], true, null, null).Value);
                    context.AvailabilityRules.Add(AvailabilityRule.Create(e.EstablishmentId, id, e.SiteId, day, new TimeOnly(14, 0), new TimeOnly(18, 0), [e.Act30Id], day % 2 == 0, null, null).Value);
                }
            }

            await context.SaveChangesAsync();
        }

        // 2 000 périodes réservées (une toutes les deux heures, 30 minutes) et 20 blocages par praticien, de J-90 à J+77.
        foreach (var id in professionals)
        {
            await ExecuteAsync(
                """
                INSERT INTO "Slots" ("Id","EstablishmentId","ProfessionalId","SiteId","Start","End","State","Reason","CreatedAt","UpdatedAt")
                SELECT gen_random_uuid(), @e, @p, @s, t, t + interval '30 minutes', 'booked', NULL, now(), now()
                FROM (SELECT date_trunc('day', now()) - interval '90 days' + g * interval '2 hours' AS t FROM generate_series(0, 1999) g) x
                """,
                ("e", e.EstablishmentId), ("p", id), ("s", e.SiteId));
            await ExecuteAsync(
                """
                INSERT INTO "Slots" ("Id","EstablishmentId","ProfessionalId","SiteId","Start","End","State","Reason","CreatedAt","UpdatedAt")
                SELECT gen_random_uuid(), @e, @p, NULL, t, t + interval '30 minutes', 'blocked', 'Mesure', now(), now()
                FROM (SELECT date_trunc('day', now()) - interval '90 days' + g * interval '2 hours' + interval '1 hour' AS t FROM generate_series(0, 1999, 100) g) x
                """,
                ("e", e.EstablishmentId), ("p", id));
        }

        await ExecuteAsync("ANALYZE \"Slots\"");
        var secretary = AgendaIdentity.Secretary(e.EstablishmentId);
        var from = DateTime.UtcNow.Date.AddDays(1);
        var to = from.AddDays(31);

        var warmup = await AgendaAsync(secretary, from, to);
        warmup.StatusCode.ShouldBe(HttpStatusCode.OK);
        var timings = new List<long>();
        for (var i = 0; i < 15; i++)
        {
            var watch = Stopwatch.StartNew();
            var response = await AgendaAsync(secretary, from, to);
            watch.Stop();
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            timings.Add(watch.ElapsedMilliseconds);
        }

        var body = await (await AgendaAsync(secretary, from, to)).Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("availability").GetArrayLength().ShouldBeGreaterThan(100);
        body.GetProperty("blocks").GetArrayLength().ShouldBeGreaterThan(0);

        timings.Sort();
        Console.WriteLine($"CT-15-019 agenda (10 practitioners, 31 days, {body.GetProperty("availability").GetArrayLength()} availabilities, {body.GetProperty("blocks").GetArrayLength()} blocks, 15 runs, HTTP included): median {timings[timings.Count / 2]} ms, max {timings[^1]} ms");
        timings[timings.Count / 2].ShouldBeLessThan(600, "D14 targets 300 ms; the bound includes the in-process HTTP hop and CI variance.");

        await ExplainAsync(
            "blocks of the agenda (healthy_app, RLS, 10 practitioners, 31 days)",
            await AgendaDatabase.OpenAsync(_database.AppConnectionString, e.EstablishmentId),
            "SELECT * FROM \"Slots\" WHERE \"State\" = 'blocked' AND \"Start\" < @to AND @from < \"End\" AND \"ProfessionalId\" = ANY(@ids) ORDER BY \"Start\"",
            ("from", from), ("to", to), ("ids", professionals.ToArray()));
        await ExplainAsync(
            "occupied periods of one practitioner over 8 days (healthy_appointment_system, view professional_occupied_periods)",
            await AgendaDatabase.OpenAsync(_database.SystemConnectionString),
            "SELECT \"Start\", \"End\" FROM professional_occupied_periods WHERE \"ProfessionalId\" = @p AND \"Start\" < @to AND @from < \"End\"",
            ("from", from), ("to", from.AddDays(8)), ("p", first));
    }

    private static async Task ExplainAsync(string title, NpgsqlConnection connection, string sql, params (string Name, object Value)[] parameters)
    {
        await using (connection)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "EXPLAIN (ANALYZE, BUFFERS) " + sql;
            foreach (var (name, value) in parameters)
                command.Parameters.AddWithValue(name, value);

            Console.WriteLine($"EXPLAIN {title}");
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                Console.WriteLine("  " + reader.GetString(0));
        }
    }
}
