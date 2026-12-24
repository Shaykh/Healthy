using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Appointment.Infrastructure.Persistence;
using Healthy.Appointment.IntegrationTests.Agenda;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Compliance;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Shouldly;

namespace Healthy.Appointment.IntegrationTests.Booking;

/// <summary>Contrôles de réservation (US-003 c1, US-005 c1) par les vrais consommateurs sur PostgreSQL, et mineurs de la contre-revue (REV-16-023, 025).</summary>
public sealed partial class BookingApiTests
{
    private async Task ConsumeAsync<TEvent>(TEvent integrationEvent) where TEvent : IntegrationEvent
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IIntegrationEventHandler<TEvent>>().HandleAsync(integrationEvent);
    }

    private static async Task<(string Code, JsonElement Problem)> RefusalAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (problem.GetProperty("code").GetString()!, problem);
    }

    [Fact]
    public async Task Given_ConsentAndProfileEvents_When_Booking_Then_RefusedUntilBothAreKnownAndAgainAfterRevocation()
    {
        var e = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        await AddRuleAsync(e);
        var slot = (await FreeSlotsAsync(e, e.Act30Id, NextMonday()))[0];
        var patient = Guid.NewGuid();
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        Task<HttpResponseMessage> BookAsync() => PatientAsync(patient, HttpMethod.Post, "/api/v1/appointments", Booking(e, slot, patient), true, eligible: false);

        (await RefusalAsync(await BookAsync())).Code.ShouldBe("appointment.consent_required");

        await ConsumeAsync(new ConsentGrantedIntegrationEvent { ConsentId = first, PatientId = patient, Kind = "data_processing", OccurredOn = DateTime.UtcNow });
        var unknown = await RefusalAsync(await BookAsync());
        unknown.Code.ShouldBe("appointment.profile_incomplete");
        unknown.Problem.GetProperty("missingFields").GetArrayLength().ShouldBe(0);

        await ConsumeAsync(new PatientRegisteredIntegrationEvent { PatientId = patient, MissingFields = ["gender"], OccurredOn = DateTime.UtcNow });
        var incomplete = await RefusalAsync(await BookAsync());
        incomplete.Problem.GetProperty("missingFields")[0].GetString().ShouldBe("gender");

        await ConsumeAsync(new PatientProfileUpdatedIntegrationEvent { PatientId = patient, MissingFields = [], OccurredOn = DateTime.UtcNow });
        await ConsumeAsync(new ConsentRevokedIntegrationEvent { ConsentId = first, PatientId = patient, Kind = "data_processing", OccurredOn = DateTime.UtcNow });
        (await RefusalAsync(await BookAsync())).Code.ShouldBe("appointment.consent_required");

        await ConsumeAsync(new ConsentGrantedIntegrationEvent { ConsentId = second, PatientId = patient, Kind = "data_processing", OccurredOn = DateTime.UtcNow });
        (await BookAsync()).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Given_DependentEvents_When_Consumed_Then_GuardianshipAndProfileAreBothProjected_AndErasedWithTheAccount()
    {
        var (parent, child) = (Guid.NewGuid(), Guid.NewGuid());
        await ConsumeAsync(new ConsentGrantedIntegrationEvent { ConsentId = Guid.NewGuid(), PatientId = parent, Kind = "data_processing", OccurredOn = DateTime.UtcNow });
        await ConsumeAsync(new DependentAddedIntegrationEvent
        {
            GuardianPatientId = parent,
            DependentPatientId = child,
            GuardianKind = "legal_representative",
            MissingFields = ["gender"],
            OccurredOn = DateTime.UtcNow
        });
        await ConsumeAsync(new DependentUpdatedIntegrationEvent
        {
            GuardianPatientId = parent,
            DependentPatientId = child,
            GuardianKind = "legal_representative",
            MissingFields = [],
            OccurredOn = DateTime.UtcNow
        });

        (await ScalarAsync("SELECT count(*) FROM guardianships WHERE dependent_patient_id = @c", ("c", child))).ShouldBe(1);
        (await ScalarAsync("SELECT count(*) FROM \"BookingProfiles\" WHERE \"PatientId\" = @c AND cardinality(\"MissingFields\") = 0", ("c", child))).ShouldBe(1);

        await ConsumeAsync(new PatientAccountDeletedIntegrationEvent { PatientId = parent, AnonymisedDependentIds = [child], OccurredOn = DateTime.UtcNow });
        await ConsumeAsync(new ConsentGrantedIntegrationEvent { ConsentId = Guid.NewGuid(), PatientId = parent, Kind = "data_processing", OccurredOn = DateTime.UtcNow });

        (await ScalarAsync("SELECT count(*) FROM \"BookingConsents\" WHERE \"PatientId\" = @p", ("p", parent))).ShouldBe(0);
        (await ScalarAsync("SELECT count(*) FROM \"BookingProfiles\" WHERE \"PatientId\" IN (@p, @c) AND \"Erased\" AND \"MissingFields\" IS NULL", ("p", parent), ("c", child))).ShouldBe(2);
    }

    [Fact] // REV-16-025 : échec après la première annulation, puis reprise.
    public async Task Given_FailureAfterTheFirstCancellation_When_TheDeletionIsReplayed_Then_EachAppointmentIsCancelledOnce()
    {
        var e = await _database.SeedEstablishmentAsync(Guid.NewGuid());
        await AddRuleAsync(e);
        var patient = Guid.NewGuid();
        var slots = await FreeSlotsAsync(e, e.Act30Id, NextMonday());
        await BookIdAsync(e, slots[0], patient);
        await BookIdAsync(e, slots[2], patient);
        await ScalarAsync("""
            CREATE FUNCTION fail_second_cancellation() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
              IF NEW."Status" = 'cancelled' AND EXISTS (SELECT 1 FROM "Appointments" a WHERE a."PatientId" = NEW."PatientId" AND a."Status" = 'cancelled' AND a."Id" <> NEW."Id") THEN
                RAISE EXCEPTION 'injected failure';
              END IF;
              RETURN NEW;
            END $$;
            CREATE TRIGGER fail_second_cancellation BEFORE UPDATE ON "Appointments" FOR EACH ROW EXECUTE FUNCTION fail_second_cancellation();
            SELECT 0
            """);
        var message = new PatientAccountDeletedIntegrationEvent { PatientId = patient, OccurredOn = DateTime.UtcNow };

        await Should.ThrowAsync<Exception>(() => ConsumeAsync(message));
        (await ScalarAsync("SELECT count(*) FROM \"Appointments\" WHERE \"PatientId\" = @p AND \"Status\" = 'cancelled'", ("p", patient))).ShouldBe(1);

        await ScalarAsync("DROP TRIGGER fail_second_cancellation ON \"Appointments\"; SELECT 0");
        await ConsumeAsync(message);

        (await ScalarAsync("SELECT count(*) FROM \"Appointments\" WHERE \"PatientId\" = @p AND \"Status\" = 'cancelled'", ("p", patient))).ShouldBe(2);
        (await ScalarAsync("SELECT count(*) FROM \"OutboxMessages\" WHERE \"RoutingKey\" = 'appointment.cancelled.v2'")).ShouldBe(2);
    }

    [Fact] // REV-16-023 : retour arrière possible quand une inscription a reçu deux offres du même créneau.
    public async Task Given_TwoOffersOfTheSameEntryAndSlot_When_RollingBackTheReviewFixes_Then_TheNewestIsKept()
    {
        var (entry, slot, older, newer) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        foreach (var (id, age) in new[] { (older, 2), (newer, 1) })
        {
            await ScalarAsync(
                """
                WITH i AS (INSERT INTO "WaitlistOffers" ("Id","EntryId","PatientId","RecipientPatientId","SlotEstablishmentId","ProfessionalId","SiteId","ActId","ActLabel","SiteName",
                  "ProfessionalDisplayName","Start","End","SlotId","ExpiresAt","Status","CreatedAt","UpdatedAt","ReleaseId")
                VALUES (@id,@e,@e,@e,@e,@e,@e,@e,'a','s','p',now(),now(),@s,now(),'expired',now() - make_interval(hours => @h),now(),@id) RETURNING 1) SELECT count(*) FROM i
                """,
                ("id", id), ("e", entry), ("s", slot), ("h", age));
        }

        var options = new DbContextOptionsBuilder<AppointmentDbContext>().UseNpgsql(PostgreSqlFixture.ToMigratorConnectionString(_database.AdminConnectionString)).Options;
        await using (var context = new AppointmentDbContext(options))
        {
            await context.GetService<IMigrator>().MigrateAsync("20261224113158_AddBooking");
            await context.Database.MigrateAsync();
        }

        (await ScalarAsync("SELECT count(*) FROM \"WaitlistOffers\" WHERE \"Id\" = @id", ("id", newer))).ShouldBe(1);
        (await ScalarAsync("SELECT count(*) FROM \"WaitlistOffers\"")).ShouldBe(1);
    }
}
