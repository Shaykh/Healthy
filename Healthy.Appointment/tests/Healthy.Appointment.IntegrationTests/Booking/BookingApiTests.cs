using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.IntegrationTests.Agenda;
using Healthy.Appointment.IntegrationTests.Infrastructure;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Shared.Testing.Containers;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Shouldly;

namespace Healthy.Appointment.IntegrationTests.Booking;

/// <summary>
/// Réservation, annulation, report et liste d'attente par l'API réelle sur PostgreSQL (CT-16-001, 003, 004, 007 et suivants) : concurrence sur un créneau (RG-032), plafond de trois
/// rendez-vous à venir (RG-035), chevauchement d'un patient entre établissements, portée des lectures, offres de la liste d'attente et leur expiration.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed partial class BookingApiTests(PostgreSqlFixture postgres) : IAsyncLifetime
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

    private static DateTime NextMonday() => DateTime.UtcNow.Date.AddDays(((int)DayOfWeek.Monday - (int)DateTime.UtcNow.DayOfWeek + 7) % 7 + 7);

    private async Task<HttpResponseMessage> PatientAsync(Guid patient, HttpMethod method, string url, object? body = null, bool idempotent = false, bool eligible = true)
    {
        // Contrôles de réservation (US-003 c1, US-005 c1) : les patients de ces tests ont consenti et complété leur profil, sauf demande contraire.
        if (eligible)
            await _database.AllowPatientAsync(patient);
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Add("X-Test-Sub", "kc-patient-" + patient);
        request.Headers.Add("X-Test-Roles", "patient");
        request.Headers.Add("X-Test-Patient", patient.ToString());
        if (idempotent)
            request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return await _client.SendAsync(request);
    }

    private async Task AddRuleAsync(SeededAgendaEstablishment e, int weekday = 1, string start = "08:00", string end = "12:00")
    {
        var response = await _client.SendAsAsync(AgendaIdentity.Practitioner(e.ProfessionalId, e.EstablishmentId), HttpMethod.Post, "/api/v1/availability-rules",
            new { professionalId = e.ProfessionalId, siteId = e.SiteId, weekday, startTime = start, endTime = end, actIds = new[] { e.Act30Id, e.Act45Id }, onlineBooking = true }, idempotent: true);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    private async Task<JsonElement> FreeSlotsAsync(SeededAgendaEstablishment e, Guid actId, DateTime day)
    {
        var url = $"/api/v1/slots?professionalId={e.ProfessionalId}&actId={actId}&from={Uri.EscapeDataString(day.ToString("O"))}&to={Uri.EscapeDataString(day.AddDays(1).ToString("O"))}";
        var response = await _client.SendAsAsync(null, HttpMethod.Get, url);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static object Booking(SeededAgendaEstablishment e, JsonElement slot, Guid patient, Guid? offer = null) => new
    {
        professionalId = e.ProfessionalId,
        siteId = e.SiteId,
        actId = slot.GetProperty("actId").GetGuid(),
        start = slot.GetProperty("start").GetDateTime(),
        slotId = slot.GetProperty("id").GetGuid(),
        patientId = patient,
        type = "first",
        paymentMode = "on_site",
        waitlistOfferId = offer
    };

    [Fact]
    public async Task Given_OneSlotAndTwoPatients_When_BookingConcurrently_Then_OneWinsAndTheOtherGets409()
    {
        var e = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        await AddRuleAsync(e);
        var slot = (await FreeSlotsAsync(e, e.Act30Id, NextMonday()))[0];
        var (p1, p2) = (Guid.NewGuid(), Guid.NewGuid());

        var results = await Task.WhenAll(
            PatientAsync(p1, HttpMethod.Post, "/api/v1/appointments", Booking(e, slot, p1), true),
            PatientAsync(p2, HttpMethod.Post, "/api/v1/appointments", Booking(e, slot, p2), true));

        results.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        var loser = results.Single(r => r.StatusCode == HttpStatusCode.Conflict);
        var problem = await loser.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("code").GetString().ShouldBe("appointment.slot_unavailable");
        // US-031 c1 : même quand la course est perdue à l'écriture (23P01), le perdant reçoit les trois créneaux suivants.
        problem.GetProperty("alternatives").GetArrayLength().ShouldBe(3);
    }

    [Fact]
    public async Task Given_ASlotAlreadyBooked_When_BookingAgain_Then_409WithAlternatives()
    {
        var e = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        await AddRuleAsync(e);
        var slots = await FreeSlotsAsync(e, e.Act30Id, NextMonday());
        var (p1, p2) = (Guid.NewGuid(), Guid.NewGuid());
        (await PatientAsync(p1, HttpMethod.Post, "/api/v1/appointments", Booking(e, slots[0], p1), true)).StatusCode.ShouldBe(HttpStatusCode.Created);

        var conflict = await PatientAsync(p2, HttpMethod.Post, "/api/v1/appointments", Booking(e, slots[0], p2), true);

        conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await conflict.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("code").GetString().ShouldBe("appointment.slot_unavailable");
        problem.GetProperty("alternatives").GetArrayLength().ShouldBeInRange(1, 3);
    }

    [Fact]
    public async Task Given_FiveConcurrentBookingsOfOnePatient_When_Booking_Then_ExactlyThreeAreCreated()
    {
        var e = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        await AddRuleAsync(e, start: "08:00", end: "14:00");
        var slots = await FreeSlotsAsync(e, e.Act30Id, NextMonday());
        var patient = Guid.NewGuid();

        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(i => PatientAsync(patient, HttpMethod.Post, "/api/v1/appointments", Booking(e, slots[i * 2], patient), true)));

        results.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(3);
        foreach (var refused in results.Where(r => r.StatusCode != HttpStatusCode.Created))
        {
            refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await refused.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("appointment.too_many_upcoming");
        }
    }

    [Fact]
    public async Task Given_AnAppointmentInOneEstablishment_When_BookingAnOverlapInAnother_Then_409PatientOverlap()
    {
        var cabinet = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        var clinic = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        await AddRuleAsync(cabinet);
        await AddRuleAsync(clinic);
        var patient = Guid.NewGuid();
        var first = (await FreeSlotsAsync(cabinet, cabinet.Act30Id, NextMonday()))[0];
        var second = (await FreeSlotsAsync(clinic, clinic.Act30Id, NextMonday()))[0];
        (await PatientAsync(patient, HttpMethod.Post, "/api/v1/appointments", Booking(cabinet, first, patient), true)).StatusCode.ShouldBe(HttpStatusCode.Created);

        var overlap = await PatientAsync(patient, HttpMethod.Post, "/api/v1/appointments", Booking(clinic, second, patient), true);

        overlap.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await overlap.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("appointment.patient_overlap");
    }

    [Fact]
    public async Task Given_ABookedAppointment_When_Reading_Then_OnlyTheOwnerAndItsEstablishmentSeeIt()
    {
        var e = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        var other = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        await AddRuleAsync(e);
        var patient = Guid.NewGuid();
        var slot = (await FreeSlotsAsync(e, e.Act30Id, NextMonday()))[0];
        var created = await PatientAsync(patient, HttpMethod.Post, "/api/v1/appointments", Booking(e, slot, patient), true);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        (await PatientAsync(patient, HttpMethod.Get, $"/api/v1/appointments/{id}")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await PatientAsync(Guid.NewGuid(), HttpMethod.Get, $"/api/v1/appointments/{id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _client.SendAsAsync(AgendaIdentity.Secretary(e.EstablishmentId), HttpMethod.Get, $"/api/v1/appointments/{id}")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await _client.SendAsAsync(AgendaIdentity.Secretary(other.EstablishmentId), HttpMethod.Get, $"/api/v1/appointments/{id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var agenda = await _client.SendAsAsync(AgendaIdentity.Secretary(e.EstablishmentId), HttpMethod.Get,
            $"/api/v1/agenda?from={Uri.EscapeDataString(NextMonday().ToString("O"))}&to={Uri.EscapeDataString(NextMonday().AddDays(1).ToString("O"))}");
        (await agenda.Content.ReadAsStringAsync()).ShouldContain(id.ToString());
    }

    [Fact]
    public async Task Given_ABookedAppointment_When_CancellingWithAFreeTextReason_Then_TheSlotIsFreeAgainAndTheReasonIsNotLeaked()
    {
        var e = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        await AddRuleAsync(e);
        var patient = Guid.NewGuid();
        var slot = (await FreeSlotsAsync(e, e.Act30Id, NextMonday()))[0];
        var created = await PatientAsync(patient, HttpMethod.Post, "/api/v1/appointments", Booking(e, slot, patient), true);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var cancelled = await PatientAsync(patient, HttpMethod.Post, $"/api/v1/appointments/{id}/cancel", new { reason = "free-text-reason-xyz" });

        cancelled.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await PatientAsync(patient, HttpMethod.Post, $"/api/v1/appointments/{id}/cancel", new { })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await FreeSlotsAsync(e, e.Act30Id, NextMonday()))[0].GetProperty("state").GetString().ShouldBe("free");

        await using var admin = new NpgsqlConnection(_database.AdminConnectionString);
        await admin.OpenAsync();
        await using var command = admin.CreateCommand();
        command.CommandText = "SELECT count(*) FROM \"OutboxMessages\" WHERE \"PayloadJson\" LIKE '%free-text-reason-xyz%'";
        ((long)(await command.ExecuteScalarAsync())!).ShouldBe(0);
        command.CommandText = "SELECT count(*) FROM \"OutboxMessages\" WHERE \"RoutingKey\" = 'appointment.cancelled.v2'";
        ((long)(await command.ExecuteScalarAsync())!).ShouldBe(1); // l'événement existe, sans le motif
    }

    [Fact]
    public async Task Given_AnAppointment_When_ReschedulingToAnotherActOfTheSameProfessional_Then_TheSameIdMovesAndAnotherProfessionalIsRefused()
    {
        var professional = Guid.NewGuid();
        var e = await _database.SeedEstablishmentAsync(professional);
        var otherProfessional = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        await AddRuleAsync(e);
        var patient = Guid.NewGuid();
        var slots = await FreeSlotsAsync(e, e.Act30Id, NextMonday());
        var created = await PatientAsync(patient, HttpMethod.Post, "/api/v1/appointments", Booking(e, slots[0], patient), true);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var target = slots[4];
        var moved = await PatientAsync(patient, HttpMethod.Post, $"/api/v1/appointments/{id}/reschedule",
            new { newSlot = new { professionalId = e.ProfessionalId, siteId = e.SiteId, actId = e.Act30Id, start = target.GetProperty("start").GetDateTime(), slotId = target.GetProperty("id").GetGuid() } }, true);
        moved.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await moved.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid().ShouldBe(id);

        var foreign = await PatientAsync(patient, HttpMethod.Post, $"/api/v1/appointments/{id}/reschedule",
            new { newSlot = new { professionalId = otherProfessional.ProfessionalId, siteId = e.SiteId, actId = otherProfessional.Act30Id, start = slots[6].GetProperty("start").GetDateTime(), slotId = Guid.NewGuid() } }, true);
        foreign.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await foreign.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("appointment.invalid_slot");
    }

    [Fact]
    public async Task Given_AnUnpublishedListing_When_ListingSlotsAndBooking_Then_NothingIsOfferedAndBookingIsRefused()
    {
        var e = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        await AddRuleAsync(e);
        var patient = Guid.NewGuid();
        var slot = (await FreeSlotsAsync(e, e.Act30Id, NextMonday()))[0];
        await using (var admin = new NpgsqlConnection(_database.AdminConnectionString))
        {
            await admin.OpenAsync();
            await using var command = admin.CreateCommand();
            command.CommandText = "UPDATE \"Listings\" SET \"Published\" = false WHERE \"TargetId\" = @id";
            command.Parameters.AddWithValue("id", e.ProfessionalId);
            await command.ExecuteNonQueryAsync();
        }

        (await FreeSlotsAsync(e, e.Act30Id, NextMonday())).GetArrayLength().ShouldBe(0);
        var refused = await PatientAsync(patient, HttpMethod.Post, "/api/v1/appointments", Booking(e, slot, patient), true);
        (await refused.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("appointment.not_bookable");
    }

    [Fact]
    public async Task Given_AWaitlistedPatient_When_TheSlotIsReleased_Then_TheOfferIsReadableBookableOnceAndExpiresToTheNextCandidate()
    {
        var e = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        await AddRuleAsync(e);
        var (holder, waiting, next) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var slot = (await FreeSlotsAsync(e, e.Act30Id, NextMonday()))[0];
        var created = await PatientAsync(holder, HttpMethod.Post, "/api/v1/appointments", Booking(e, slot, holder), true);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        foreach (var patient in new[] { waiting, next })
        {
            var join = await PatientAsync(patient, HttpMethod.Post, "/api/v1/waitlist", new { professionalId = e.ProfessionalId, patientId = patient }, true);
            join.StatusCode.ShouldBe(HttpStatusCode.Created);
            await Task.Delay(20);
        }

        (await PatientAsync(waiting, HttpMethod.Post, "/api/v1/waitlist", new { professionalId = e.ProfessionalId, patientId = waiting }, true)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await PatientAsync(holder, HttpMethod.Post, $"/api/v1/appointments/{id}/cancel", new { })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var offerId = await ReadOfferIdAsync(waiting);
        (await PatientAsync(next, HttpMethod.Get, $"/api/v1/waitlist/offers/{offerId}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // L'offre échoit : la tâche périodique passe au candidat suivant (D12).
        await using (var admin = new NpgsqlConnection(_database.AdminConnectionString))
        {
            await admin.OpenAsync();
            await using var command = admin.CreateCommand();
            command.CommandText = "UPDATE \"WaitlistOffers\" SET \"ExpiresAt\" = now() - interval '1 minute' WHERE \"Id\" = @id";
            command.Parameters.AddWithValue("id", offerId);
            await command.ExecuteNonQueryAsync();
        }

        using (var scope = _factory.Services.CreateScope())
            (await scope.ServiceProvider.GetRequiredService<WaitlistOfferExpiryService>().RunOnceAsync()).ShouldBe(1);

        var late = await PatientAsync(waiting, HttpMethod.Post, "/api/v1/appointments", Booking(e, slot, waiting, offerId), true);
        late.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await late.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("appointment.offer_expired");

        var nextOffer = await ReadOfferIdAsync(next);
        var booked = await PatientAsync(next, HttpMethod.Post, "/api/v1/appointments", Booking(e, slot, next, nextOffer), true);
        booked.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Given_ABookedAppointmentWhoseRuleWasDeleted_When_TheProfessionalIsSuspended_Then_ItIsCancelledByTheEstablishment()
    {
        var e = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        await AddRuleAsync(e);
        var patient = Guid.NewGuid();
        var slot = (await FreeSlotsAsync(e, e.Act30Id, NextMonday()))[0];
        var created = await PatientAsync(patient, HttpMethod.Post, "/api/v1/appointments", Booking(e, slot, patient), true);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        await using (var admin = new NpgsqlConnection(_database.AdminConnectionString))
        {
            await admin.OpenAsync();
            await using var delete = admin.CreateCommand();
            delete.CommandText = "DELETE FROM \"AvailabilityRules\"";
            await delete.ExecuteNonQueryAsync();
        }

        // D10 : les établissements viennent des rendez-vous (portée système en lecture), pas des plages supprimées.
        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<IIntegrationEventHandler<ProfessionalSuspendedIntegrationEvent>>()
                .HandleAsync(new ProfessionalSuspendedIntegrationEvent { ProfessionalId = e.ProfessionalId, Until = null, CancelUpcomingAppointments = true, OccurredOn = DateTime.UtcNow });

        var read = await PatientAsync(patient, HttpMethod.Get, $"/api/v1/appointments/{id}");
        var body = await read.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("status").GetString().ShouldBe("cancelled");
        body.GetProperty("cancelledBy").GetString().ShouldBe("establishment");
    }

    private async Task<Guid> ReadOfferIdAsync(Guid patient)
    {
        await using var admin = new NpgsqlConnection(_database.AdminConnectionString);
        await admin.OpenAsync();
        await using var command = admin.CreateCommand();
        command.CommandText = "SELECT o.\"Id\" FROM \"WaitlistOffers\" o JOIN \"WaitlistEntries\" e ON e.\"Id\" = o.\"EntryId\" WHERE e.\"PatientId\" = @p AND o.\"Status\" = 'open'";
        command.Parameters.AddWithValue("p", patient);
        var id = await command.ExecuteScalarAsync();
        id.ShouldNotBeNull();
        var offer = await PatientAsync(patient, HttpMethod.Get, $"/api/v1/waitlist/offers/{id}");
        offer.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (Guid)id;
    }

    [Fact]
    public async Task Given_NoContext_When_ReadingBookingConditions_Then_200Anonymously()
    {
        var e = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        await AddRuleAsync(e);

        var response = await _client.SendAsAsync(null, HttpMethod.Get, $"/api/v1/booking-conditions?professionalId={e.ProfessionalId}&siteId={e.SiteId}&actId={e.Act30Id}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
