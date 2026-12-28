using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.IntegrationTests.Agenda;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Shouldly;

namespace Healthy.Appointment.IntegrationTests.Booking;

/// <summary>Correctifs de la revue de fin d'itération 16, sur PostgreSQL (RLS, index, concurrence).</summary>
public sealed partial class BookingApiTests
{
    private async Task<Guid> BookIdAsync(SeededAgendaEstablishment e, JsonElement slot, Guid patient)
    {
        var created = await PatientAsync(patient, HttpMethod.Post, "/api/v1/appointments", Booking(e, slot, patient), true);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private Task<HttpResponseMessage> JoinAsync(SeededAgendaEstablishment e, Guid patient) =>
        PatientAsync(patient, HttpMethod.Post, "/api/v1/waitlist", new { professionalId = e.ProfessionalId, patientId = patient }, true);

    private static object NewSlot(SeededAgendaEstablishment e, JsonElement slot) => new
    {
        newSlot = new { professionalId = e.ProfessionalId, siteId = e.SiteId, actId = e.Act30Id, start = slot.GetProperty("start").GetDateTime(), slotId = slot.GetProperty("id").GetGuid() }
    };

    private async Task<long> ScalarAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var admin = new NpgsqlConnection(_database.AdminConnectionString);
        await admin.OpenAsync();
        await using var command = admin.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        return Convert.ToInt64(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);
    }

    private Task<long> OpenOffersAsync(Guid patient) =>
        ScalarAsync("SELECT count(*) FROM \"WaitlistOffers\" WHERE \"PatientId\" = @p AND \"Status\" = 'open' AND \"ExpiresAt\" > now()", ("p", patient));

    [Fact] // REV-16-003
    public async Task Given_AnExpiredEntryOrTwoConcurrentJoins_When_Joining_Then_201AndNever500()
    {
        var e = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        var (expired, racing) = (Guid.NewGuid(), Guid.NewGuid());
        (await JoinAsync(e, expired)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await ScalarAsync("WITH u AS (UPDATE \"WaitlistEntries\" SET \"WantedTo\" = now() - interval '1 minute' RETURNING 1) SELECT count(*) FROM u");

        (await JoinAsync(e, expired)).StatusCode.ShouldBe(HttpStatusCode.Created);

        var results = await Task.WhenAll(JoinAsync(e, racing), JoinAsync(e, racing), JoinAsync(e, racing));
        results.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        results.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(2);
    }

    [Fact] // REV-16-004, 005 et 015
    public async Task Given_AnOfferedSlotTakenThenReleasedAgain_When_Cancelled_Then_TheSameCandidateGetsASingleNewOffer()
    {
        var e = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        await AddRuleAsync(e);
        var (holder, other, waiting, next) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var slot = (await FreeSlotsAsync(e, e.Act30Id, NextMonday()))[0];
        var first = await BookIdAsync(e, slot, holder);
        (await JoinAsync(e, waiting)).StatusCode.ShouldBe(HttpStatusCode.Created);
        await Task.Delay(20);
        (await JoinAsync(e, next)).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await _client.SendAsAsync(AgendaIdentity.Secretary(e.EstablishmentId), HttpMethod.Post, $"/api/v1/appointments/{first}/cancel", new { })).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await OpenOffersAsync(waiting)).ShouldBe(1);

        var second = await BookIdAsync(e, slot, other);
        (await PatientAsync(other, HttpMethod.Post, $"/api/v1/appointments/{second}/cancel", new { })).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await OpenOffersAsync(waiting)).ShouldBe(1);
        (await OpenOffersAsync(next)).ShouldBe(0);
        (await ScalarAsync("SELECT count(*) FROM \"WaitlistOffers\" WHERE \"PatientId\" = @p", ("p", waiting))).ShouldBe(2);
    }

    [Fact] // REV-16-002, 014 et 015 : la portée système est ouverte avant le verrou du patient.
    public async Task Given_AWaitlistedPatient_When_Rescheduling_Then_TheOldSlotIsOffered_AndStaffAndSameSlotAreRefused()
    {
        var e = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        await AddRuleAsync(e);
        var (holder, waiting) = (Guid.NewGuid(), Guid.NewGuid());
        var slots = await FreeSlotsAsync(e, e.Act30Id, NextMonday());
        var id = await BookIdAsync(e, slots[0], holder);
        (await JoinAsync(e, waiting)).StatusCode.ShouldBe(HttpStatusCode.Created);

        var refused = await _client.SendAsAsync(AgendaIdentity.Secretary(e.EstablishmentId), HttpMethod.Post, $"/api/v1/appointments/{id}/reschedule", NewSlot(e, slots[4]), idempotent: true);
        refused.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await PatientAsync(holder, HttpMethod.Post, $"/api/v1/appointments/{id}/reschedule", NewSlot(e, slots[0]), true)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await PatientAsync(holder, HttpMethod.Post, $"/api/v1/appointments/{id}/reschedule", NewSlot(e, slots[4]), true)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await OpenOffersAsync(waiting)).ShouldBe(1);
    }

    [Fact] // REV-16-007
    public async Task Given_AStaleRead_When_Saving_Then_ConcurrentUpdate_AndConcurrentRequestsNever500()
    {
        var e = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        await AddRuleAsync(e);
        var patient = Guid.NewGuid();
        var slots = await FreeSlotsAsync(e, e.Act30Id, NextMonday());
        var id = await BookIdAsync(e, slots[0], patient);

        using (var scope = _factory.Services.CreateScope())
        {
            var accessor = scope.ServiceProvider.GetRequiredService<IEstablishmentContextAccessor>();
            using (accessor.Use(e.EstablishmentId))
            {
                var stale = await scope.ServiceProvider.GetRequiredService<IAppointmentRepository>().GetAsync(id);
                (await PatientAsync(patient, HttpMethod.Post, $"/api/v1/appointments/{id}/reschedule", NewSlot(e, slots[2]), true)).StatusCode.ShouldBe(HttpStatusCode.OK);
                stale!.Cancel(AppointmentCancelledBy.Establishment, null, DateTime.UtcNow).IsSuccess.ShouldBeTrue();

                await Should.ThrowAsync<ConcurrentUpdateException>(() => scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync());
            }
        }

        for (var i = 0; i < 4; i++)
        {
            var other = await BookIdAsync(e, slots[4 + i], Guid.NewGuid());
            var results = await Task.WhenAll(
                _client.SendAsAsync(AgendaIdentity.Secretary(e.EstablishmentId), HttpMethod.Post, $"/api/v1/appointments/{other}/cancel", new { }),
                _client.SendAsAsync(AgendaIdentity.Secretary(e.EstablishmentId), HttpMethod.Post, $"/api/v1/appointments/{other}/cancel", new { }));
            results.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
            results.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(1);
        }

        var (holder, moving) = (Guid.NewGuid(), await FreeSlotsAsync(e, e.Act30Id, NextMonday().AddDays(7)));
        var last = await BookIdAsync(e, moving[0], holder);
        var race = await Task.WhenAll(
            PatientAsync(holder, HttpMethod.Post, $"/api/v1/appointments/{last}/cancel", new { }),
            PatientAsync(holder, HttpMethod.Post, $"/api/v1/appointments/{last}/reschedule", NewSlot(e, moving[2]), true));
        race.ShouldAllBe(r => r.StatusCode == HttpStatusCode.OK || r.StatusCode == HttpStatusCode.Conflict);
        race.ShouldContain(r => r.StatusCode == HttpStatusCode.OK);
    }

    [Fact] // REV-16-009 et 011
    public async Task Given_ADeletedPatientAccount_When_TheEventIsConsumedTwice_Then_AppointmentsAreCancelledEntriesClosedAndReasonsErased()
    {
        var cabinet = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        var clinic = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        await AddRuleAsync(cabinet);
        await AddRuleAsync(clinic);
        var (patient, waiting) = (Guid.NewGuid(), Guid.NewGuid());
        var inCabinet = (await FreeSlotsAsync(cabinet, cabinet.Act30Id, NextMonday()))[0];
        var inClinic = (await FreeSlotsAsync(clinic, clinic.Act30Id, NextMonday()))[4];
        var later = (await FreeSlotsAsync(clinic, clinic.Act30Id, NextMonday()))[6];
        var first = await BookIdAsync(cabinet, inCabinet, patient);
        await BookIdAsync(clinic, inClinic, patient);
        var cancelledBefore = await BookIdAsync(clinic, later, patient);
        (await PatientAsync(patient, HttpMethod.Post, $"/api/v1/appointments/{cancelledBefore}/cancel", new { reason = "free-text-reason-xyz" })).StatusCode.ShouldBe(HttpStatusCode.OK);

        // REV-16-011 : le détail rend le motif au patient et à l'établissement ; la liste ne le rend pas.
        foreach (var response in new[]
                 {
                     await PatientAsync(patient, HttpMethod.Get, $"/api/v1/appointments/{cancelledBefore}"),
                     await _client.SendAsAsync(AgendaIdentity.Secretary(clinic.EstablishmentId), HttpMethod.Get, $"/api/v1/appointments/{cancelledBefore}")
                 })
            (await response.Content.ReadAsStringAsync()).ShouldContain("free-text-reason-xyz");
        (await (await PatientAsync(patient, HttpMethod.Get, "/api/v1/appointments/mine?scope=past")).Content.ReadAsStringAsync()).ShouldNotContain("free-text-reason-xyz");

        (await JoinAsync(cabinet, patient)).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await JoinAsync(cabinet, waiting)).StatusCode.ShouldBe(HttpStatusCode.Created);

        for (var i = 0; i < 2; i++)
        {
            using var scope = _factory.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IIntegrationEventHandler<PatientAccountDeletedIntegrationEvent>>()
                .HandleAsync(new PatientAccountDeletedIntegrationEvent { PatientId = patient, OccurredOn = DateTime.UtcNow });
        }

        (await ScalarAsync("SELECT count(*) FROM \"Appointments\" WHERE \"PatientId\" = @p AND \"Status\" = 'cancelled'", ("p", patient))).ShouldBe(3);
        (await ScalarAsync("SELECT count(*) FROM \"Appointments\" WHERE \"PatientId\" = @p AND \"CancellationReason\" IS NOT NULL", ("p", patient))).ShouldBe(0);
        (await ScalarAsync("SELECT count(*) FROM \"WaitlistEntries\" WHERE \"PatientId\" = @p AND \"Status\" = 'active'", ("p", patient))).ShouldBe(0);
        (await ScalarAsync("SELECT count(*) FROM \"OutboxMessages\" WHERE \"RoutingKey\" = 'appointment.cancelled.v2'")).ShouldBe(3);
        (await OpenOffersAsync(waiting)).ShouldBe(1);
        (await FreeSlotsAsync(cabinet, cabinet.Act30Id, NextMonday()))[0].GetProperty("state").GetString().ShouldBe("free");
        (await PatientAsync(patient, HttpMethod.Get, $"/api/v1/appointments/{first}")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact] // REV-16-009 : proche anonymisé avec le compte, traité comme le titulaire (RLS de la portée AccountDeletion).
    public async Task Given_ADeletedAccountWithAnAnonymisedDependent_When_Consumed_Then_TheDependentIsCancelledToo()
    {
        var e = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        await AddRuleAsync(e);
        var (parent, child, waiting) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await BookIdAsync(e, (await FreeSlotsAsync(e, e.Act30Id, NextMonday()))[0], child);
        (await JoinAsync(e, child)).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await JoinAsync(e, waiting)).StatusCode.ShouldBe(HttpStatusCode.Created);

        for (var i = 0; i < 2; i++)
        {
            using var scope = _factory.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IIntegrationEventHandler<PatientAccountDeletedIntegrationEvent>>()
                .HandleAsync(new PatientAccountDeletedIntegrationEvent { PatientId = parent, AnonymisedDependentIds = [child], OccurredOn = DateTime.UtcNow });
        }

        (await ScalarAsync("SELECT count(*) FROM \"Appointments\" WHERE \"PatientId\" = @p AND \"Status\" = 'cancelled'", ("p", child))).ShouldBe(1);
        (await ScalarAsync("SELECT count(*) FROM \"WaitlistEntries\" WHERE \"PatientId\" = @p AND \"Status\" = 'active'", ("p", child))).ShouldBe(0);
        (await OpenOffersAsync(child)).ShouldBe(0);
        (await OpenOffersAsync(waiting)).ShouldBe(1);
    }
}
