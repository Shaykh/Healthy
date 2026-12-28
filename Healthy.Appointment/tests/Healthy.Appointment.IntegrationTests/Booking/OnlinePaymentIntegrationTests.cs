using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.IntegrationTests.Agenda;
using Healthy.Appointment.IntegrationTests.Infrastructure;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Payment;
using Healthy.Shared.Testing.Containers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Shouldly;

namespace Healthy.Appointment.IntegrationTests.Booking;

/// <summary>
/// Retenue, expiration et résultat du paiement sur PostgreSQL réel (itération 17, CT-17-001, 006, 007, 012) : courses entre paiement, expiration, annulation et autre réservation sous les contraintes
/// d'exclusion, verrous de ligne et RLS. Horloge injectée : lundi 01/03/2027 06:00 UTC.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class OnlinePaymentIntegrationTests(PostgreSqlFixture postgres) : IAsyncLifetime
{
    private const int Rounds = 6;

    private static readonly DateTime Monday = new(2027, 3, 1, 0, 0, 0, DateTimeKind.Utc);
    private readonly MutableClock _clock = new(Monday.AddHours(6));
    private AgendaDatabase _database = null!;
    private AgendaApiFactory _factory = null!;
    private WebApplicationFactory<Program> _app = null!;
    private HttpClient _client = null!;

    private sealed class MutableClock(DateTime start) : TimeProvider
    {
        private long _ticks = start.Ticks;

        public void Advance(TimeSpan duration) => Interlocked.Add(ref _ticks, duration.Ticks);

        public override DateTimeOffset GetUtcNow() => new(new DateTime(Interlocked.Read(ref _ticks), DateTimeKind.Utc));
    }

    public async Task InitializeAsync()
    {
        _database = await AgendaDatabase.CreateAsync(postgres);
        _factory = new AgendaApiFactory(_database);
        _app = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Booking:OnlinePaymentEnabled", "true");
            builder.UseSetting("Booking:PaymentExpiry:Enabled", "false");
            builder.UseSetting("Agenda:WaitlistOffers:Enabled", "false");
            builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(_clock));
        });
        _client = _app.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
        await _factory.DisposeAsync();
    }

    private async Task<HttpResponseMessage> PatientAsync(Guid patient, HttpMethod method, string url, object? body = null)
    {
        await _database.AllowPatientAsync(patient);
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Add("X-Test-Sub", "kc-patient-" + patient);
        request.Headers.Add("X-Test-Roles", "patient");
        request.Headers.Add("X-Test-Patient", patient.ToString());
        if (method == HttpMethod.Post)
            request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return await _client.SendAsync(request);
    }

    private async Task<SeededAgendaEstablishment> SeedAsync(Guid? professional = null, int weekday = 1)
    {
        var e = await _database.SeedEstablishmentAsync(professional ?? Guid.NewGuid());
        var response = await _client.SendAsAsync(AgendaIdentity.Practitioner(e.ProfessionalId, e.EstablishmentId), HttpMethod.Post, "/api/v1/availability-rules",
            new { professionalId = e.ProfessionalId, siteId = e.SiteId, weekday, startTime = "08:00", endTime = "14:00", actIds = new[] { e.Act30Id }, onlineBooking = true }, idempotent: true);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        // Les actes du jeu commun sont gratuits : un tarif est posé pour qu'un paiement en ligne soit proposé.
        await using var admin = new NpgsqlConnection(_database.AdminConnectionString);
        await admin.OpenAsync();
        await using var fee = admin.CreateCommand();
        fee.CommandText = "UPDATE \"Acts\" SET \"FeeXof\" = 15000 WHERE \"Id\" = @id";
        fee.Parameters.AddWithValue("id", e.Act30Id);
        (await fee.ExecuteNonQueryAsync()).ShouldBe(1);
        return e;
    }

    private async Task<List<JsonElement>> FreeSlotsAsync(SeededAgendaEstablishment e)
    {
        var url = $"/api/v1/slots?professionalId={e.ProfessionalId}&actId={e.Act30Id}&from={Uri.EscapeDataString(Monday.AddDays(7).ToString("O"))}&to={Uri.EscapeDataString(Monday.AddDays(8).ToString("O"))}";
        var response = await _client.SendAsAsync(null, HttpMethod.Get, url);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().ToList();
    }

    private Task<HttpResponseMessage> BookAsync(SeededAgendaEstablishment e, JsonElement slot, Guid patient, string mode = "online") =>
        PatientAsync(patient, HttpMethod.Post, "/api/v1/appointments", new
        {
            professionalId = e.ProfessionalId,
            siteId = e.SiteId,
            actId = e.Act30Id,
            start = slot.GetProperty("start").GetDateTime(),
            slotId = slot.GetProperty("id").GetGuid(),
            paymentMode = mode
        });

    private async Task<Guid> PendingAsync(SeededAgendaEstablishment e, JsonElement slot, Guid patient)
    {
        var response = await BookAsync(e, slot, patient);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("status").GetString().ShouldBe("pending_payment");
        body.GetProperty("holdRemainingSeconds").GetInt32().ShouldBeInRange(1, 900);
        return body.GetProperty("id").GetGuid();
    }

    private async Task PayAsync(SeededAgendaEstablishment e, Guid appointmentId, Guid patient, Guid paymentId)
    {
        using var scope = _app.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IIntegrationEventHandler<PaymentSucceededIntegrationEvent>>().HandleAsync(new PaymentSucceededIntegrationEvent
        {
            PaymentId = paymentId,
            AppointmentId = appointmentId,
            PatientId = patient,
            BookedByPatientId = patient,
            AmountXof = 1,
            Channel = "orange",
            EstablishmentId = e.EstablishmentId
        });
    }

    private async Task<int> ExpireAsync()
    {
        using var scope = _app.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<PaymentHoldExpiryService>().RunOnceAsync();
    }

    private async Task<long> CountAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var admin = new NpgsqlConnection(_database.AdminConnectionString);
        await admin.OpenAsync();
        return await AgendaDatabase.ScalarAsync(admin, sql, parameters);
    }

    private Task<long> EventsAsync(string routingKey, Guid appointmentId) => CountAsync(
        "SELECT count(*) FROM \"OutboxMessages\" WHERE \"RoutingKey\" = @key AND \"PayloadJson\" LIKE @id", ("key", routingKey), ("id", $"%{appointmentId}%"));

    private Task<long> InStatusAsync(Guid appointmentId, string status) => CountAsync(
        "SELECT count(*) FROM \"Appointments\" WHERE \"Id\" = @id AND \"Status\" = @status", ("id", appointmentId), ("status", status));

    private Task<long> PeriodsAsync(Guid appointmentId, string state) => CountAsync(
        "SELECT count(*) FROM \"Slots\" WHERE \"Id\" = @id AND \"State\" = @state", ("id", appointmentId), ("state", state));

    [Fact]
    public async Task Given_AHeldSlot_When_AnotherPatientLooks_Then_ItIsNeitherListedNorBookable()
    {
        var e = await SeedAsync();
        var slots = await FreeSlotsAsync(e);
        var id = await PendingAsync(e, slots[0], Guid.NewGuid());

        (await PeriodsAsync(id, "held")).ShouldBe(1);
        (await FreeSlotsAsync(e)).Select(s => s.GetProperty("id").GetGuid()).ShouldNotContain(slots[0].GetProperty("id").GetGuid());
        (await BookAsync(e, slots[0], Guid.NewGuid(), "on_site")).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await EventsAsync("appointment.payment-requested", id)).ShouldBe(1);
        (await EventsAsync("appointment.booked", id)).ShouldBe(0);
    }

    [Fact]
    public async Task Given_AnExpiredHold_When_TwoTasksRunConcurrently_Then_ItExpiresOnceAndTheWaitlistIsServed()
    {
        var e = await SeedAsync();
        var waiting = Guid.NewGuid();
        (await PatientAsync(waiting, HttpMethod.Post, "/api/v1/waitlist", new { professionalId = e.ProfessionalId })).StatusCode.ShouldBe(HttpStatusCode.Created);
        var id = await PendingAsync(e, (await FreeSlotsAsync(e))[0], Guid.NewGuid());
        _clock.Advance(TimeSpan.FromMinutes(16));

        var expired = await Task.WhenAll(ExpireAsync(), ExpireAsync());

        expired.Sum().ShouldBe(1);
        (await InStatusAsync(id, "expired")).ShouldBe(1);
        (await CountAsync("SELECT count(*) FROM \"Slots\" WHERE \"Id\" = @id", ("id", id))).ShouldBe(0);
        (await EventsAsync("appointment.expired", id)).ShouldBe(1);
        (await CountAsync("SELECT count(*) FROM \"WaitlistOffers\" WHERE \"PatientId\" = @patient", ("patient", waiting))).ShouldBe(1);
    }

    [Fact]
    public async Task Given_AnOfferBookedOnline_When_PaidAfterExpiry_Then_TheWaitlistEntryIsSettledOnlyThen()
    {
        var e = await SeedAsync();
        var slot = (await FreeSlotsAsync(e))[0];
        var (holder, waiting) = (Guid.NewGuid(), Guid.NewGuid());
        var first = await (await BookAsync(e, slot, holder, "on_site")).Content.ReadFromJsonAsync<JsonElement>();
        (await PatientAsync(waiting, HttpMethod.Post, "/api/v1/waitlist", new { professionalId = e.ProfessionalId })).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await PatientAsync(holder, HttpMethod.Post, $"/api/v1/appointments/{first.GetProperty("id").GetGuid()}/cancel", new { })).EnsureSuccessStatusCode();
        var offerId = await OfferOfAsync(waiting);

        var booked = await PatientAsync(waiting, HttpMethod.Post, "/api/v1/appointments", new
        {
            professionalId = e.ProfessionalId,
            siteId = e.SiteId,
            actId = e.Act30Id,
            start = slot.GetProperty("start").GetDateTime(),
            slotId = slot.GetProperty("id").GetGuid(),
            paymentMode = "online",
            waitlistOfferId = offerId
        });
        booked.StatusCode.ShouldBe(HttpStatusCode.Created, await booked.Content.ReadAsStringAsync());
        var id = (await booked.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await EntriesAsync(waiting, "active")).ShouldBe(1);
        _clock.Advance(TimeSpan.FromMinutes(16));
        (await ExpireAsync()).ShouldBe(1);
        (await EntriesAsync(waiting, "active")).ShouldBe(1);

        await PayAsync(e, id, waiting, Guid.NewGuid());

        (await InStatusAsync(id, "confirmed")).ShouldBe(1);
        (await EntriesAsync(waiting, "fulfilled")).ShouldBe(1);
        (await CountAsync("SELECT count(*) FROM \"WaitlistOffers\" WHERE \"Status\" = 'open'")).ShouldBe(0);
    }

    private Task<long> EntriesAsync(Guid patient, string status) => CountAsync(
        "SELECT count(*) FROM \"WaitlistEntries\" WHERE \"PatientId\" = @patient AND \"Status\" = @status", ("patient", patient), ("status", status));

    private async Task<Guid> OfferOfAsync(Guid patient)
    {
        await using var admin = new NpgsqlConnection(_database.AdminConnectionString);
        await admin.OpenAsync();
        await using var command = admin.CreateCommand();
        command.CommandText = "SELECT \"Id\" FROM \"WaitlistOffers\" WHERE \"PatientId\" = @patient";
        command.Parameters.AddWithValue("patient", patient);
        return (Guid)(await command.ExecuteScalarAsync())!;
    }

    [Fact]
    public async Task Given_TheSamePaymentDeliveredTwiceConcurrently_When_Applying_Then_ItConfirmsOnce()
    {
        var e = await SeedAsync();
        var patient = Guid.NewGuid();
        var id = await PendingAsync(e, (await FreeSlotsAsync(e))[0], patient);
        var payment = Guid.NewGuid();

        await Task.WhenAll(PayAsync(e, id, patient, payment), PayAsync(e, id, patient, payment));

        (await InStatusAsync(id, "confirmed")).ShouldBe(1);
        (await PeriodsAsync(id, "booked")).ShouldBe(1);
        (await EventsAsync("appointment.booked", id)).ShouldBe(1);
        (await EventsAsync("appointment.payment-unapplied", id)).ShouldBe(0);
    }

    [Fact]
    public async Task Given_PaymentAgainstExpiry_When_TheyRace_Then_TheAppointmentEndsConfirmedWithItsPeriod()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var e = await SeedAsync();
            var patient = Guid.NewGuid();
            var id = await PendingAsync(e, (await FreeSlotsAsync(e))[0], patient);
            _clock.Advance(TimeSpan.FromMinutes(16));

            await Task.WhenAll(PayAsync(e, id, patient, Guid.NewGuid()), ExpireAsync());

            (await InStatusAsync(id, "confirmed")).ShouldBe(1);
            (await PeriodsAsync(id, "booked")).ShouldBe(1);
            (await EventsAsync("appointment.booked", id)).ShouldBe(1);
            (await EventsAsync("appointment.payment-unapplied", id)).ShouldBe(0);
        }
    }

    [Fact]
    public async Task Given_PaymentAgainstCancellation_When_TheyRace_Then_TheMoneyIsNeverKeptWithoutAnOutcome()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var e = await SeedAsync();
            var patient = Guid.NewGuid();
            var id = await PendingAsync(e, (await FreeSlotsAsync(e))[0], patient);

            var payment = PayAsync(e, id, patient, Guid.NewGuid());
            var cancellation = PatientAsync(patient, HttpMethod.Post, $"/api/v1/appointments/{id}/cancel", new { });
            await Task.WhenAll(payment, cancellation);

            var status = (await cancellation).StatusCode;
            var booked = await EventsAsync("appointment.booked", id);
            var unapplied = await EventsAsync("appointment.payment-unapplied", id);
            if (status == HttpStatusCode.OK)
            {
                (await InStatusAsync(id, "cancelled")).ShouldBe(1);
                (booked + unapplied).ShouldBe(1);
                (await CountAsync("SELECT count(*) FROM \"Slots\" WHERE \"Id\" = @id", ("id", id))).ShouldBe(0);
            }
            else
            {
                status.ShouldBe(HttpStatusCode.Conflict);
                (await InStatusAsync(id, "confirmed")).ShouldBe(1);
                (booked, unapplied).ShouldBe((1, 0));
                (await PeriodsAsync(id, "booked")).ShouldBe(1);
            }
        }
    }

    [Fact]
    public async Task Given_LatePaymentAgainstAnotherBookingOfTheSlot_When_TheyRace_Then_OnlyOneGetsTheSlot()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var e = await SeedAsync();
            var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
            var slot = (await FreeSlotsAsync(e))[0];
            var id = await PendingAsync(e, slot, first);
            _clock.Advance(TimeSpan.FromMinutes(16));
            (await ExpireAsync()).ShouldBeGreaterThanOrEqualTo(1);

            var payment = PayAsync(e, id, first, Guid.NewGuid());
            var booking = BookAsync(e, slot, second, "on_site");
            await Task.WhenAll(payment, booking);

            var other = (await booking).StatusCode;
            if (other == HttpStatusCode.Created)
            {
                (await InStatusAsync(id, "expired")).ShouldBe(1);
                (await EventsAsync("appointment.payment-unapplied", id)).ShouldBe(1);
                (await EventsAsync("appointment.booked", id)).ShouldBe(0);
            }
            else
            {
                other.ShouldBe(HttpStatusCode.Conflict);
                (await InStatusAsync(id, "confirmed")).ShouldBe(1);
                (await EventsAsync("appointment.booked", id)).ShouldBe(1);
                (await EventsAsync("appointment.payment-unapplied", id)).ShouldBe(0);
            }

            (await CountAsync("SELECT count(*) FROM \"Slots\" WHERE \"ProfessionalId\" = @id", ("id", e.ProfessionalId))).ShouldBe(1);
        }
    }

    [Fact]
    public async Task Given_TheSlotTakenByAnotherPatient_When_TheLatePaymentArrives_Then_TheExclusionConstraintMakesItUnapplied()
    {
        var e = await SeedAsync();
        var patient = Guid.NewGuid();
        var slot = (await FreeSlotsAsync(e))[0];
        var id = await PendingAsync(e, slot, patient);
        _clock.Advance(TimeSpan.FromMinutes(16));
        await ExpireAsync();
        (await BookAsync(e, slot, Guid.NewGuid(), "on_site")).StatusCode.ShouldBe(HttpStatusCode.Created);
        var payment = Guid.NewGuid();

        await PayAsync(e, id, patient, payment);
        await PayAsync(e, id, patient, payment);

        (await InStatusAsync(id, "expired")).ShouldBe(1);
        (await CountAsync("SELECT count(*) FROM \"OutboxMessages\" WHERE \"RoutingKey\" = 'appointment.payment-unapplied' AND \"PayloadJson\" LIKE '%slot_unavailable%'")).ShouldBe(1);
    }

    [Fact]
    public async Task Given_AnOverlappingAppointmentInAnotherEstablishment_When_TheLatePaymentArrives_Then_ItIsUnapplied()
    {
        var first = await SeedAsync();
        var second = await SeedAsync();
        var patient = Guid.NewGuid();
        var id = await PendingAsync(first, (await FreeSlotsAsync(first))[0], patient);
        _clock.Advance(TimeSpan.FromMinutes(16));
        await ExpireAsync();
        (await BookAsync(second, (await FreeSlotsAsync(second))[0], patient, "on_site")).StatusCode.ShouldBe(HttpStatusCode.Created);

        await PayAsync(first, id, patient, Guid.NewGuid());

        (await InStatusAsync(id, "expired")).ShouldBe(1);
        (await EventsAsync("appointment.payment-unapplied", id)).ShouldBe(1);
        (await EventsAsync("appointment.booked", id)).ShouldBe(0);
    }
}
