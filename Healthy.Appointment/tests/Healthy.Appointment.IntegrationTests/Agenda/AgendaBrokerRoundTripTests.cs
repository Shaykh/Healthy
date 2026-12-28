using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Appointment.IntegrationTests.Infrastructure;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Shared.Testing;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Messaging;
using Shouldly;

namespace Healthy.Appointment.IntegrationTests.Agenda;

/// <summary>
/// Aller-retour réel par RabbitMQ d'Appointment (itération 15, Task 6 ; reprend la limite n° 9 du point d'arrêt 2) : les consommateurs de <c>directory.site-changed</c>,
/// <c>staff.membership-changed</c>, <c>staff.act-changed</c> et <c>directory.establishment-settings-changed</c> construisent les projections depuis le courtier ; une plage créée par l'API
/// fait publier <c>appointment.slots-changed</c> par l'outbox et le processeur d'outbox, reçu sur le courtier ; un acte rendu non réservable en ligne (événement du courtier)
/// fait republier la valeur nulle. Le consommateur de Directory lit la même enveloppe (type partagé, mêmes options JSON) : le payload reçu est désérialisé comme Directory le fait.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class AgendaBrokerRoundTripTests(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
{
    private const string ProbeQueue = "test.appointment.slots-changed.probe";

    private static readonly string[] ConsumerQueues =
    [
        "appointment.staff.act-changed",
        "appointment.staff.membership-changed",
        "appointment.staff.professional-suspended",
        "appointment.staff.professional-profile-changed",
        "appointment.directory.establishment-settings-changed",
        "appointment.directory.site-changed"
    ];

    /// <summary>Arguments de file de l'hôte consommateur (DLX partagé) : une file pré-déclarée doit être équivalente à celle que l'hôte déclare.</summary>
    private static Dictionary<string, object?> ConsumerQueueArguments(string queue) => new()
    {
        ["x-dead-letter-exchange"] = "healthy.dlx",
        ["x-dead-letter-routing-key"] = queue + ".dlq"
    };

    /// <summary>
    /// Jour des plages dont la prochaine disponibilité est vérifiée : dans 3 jours, donc jamais aujourd'hui (le calcul part de l'instant courant et le résultat dépendrait de l'heure).
    /// </summary>
    private static DateTime TargetDay() => DateTime.UtcNow.Date.AddDays(3);

    /// <summary>Jour ISO, 1 (lundi) à 7 (dimanche).</summary>
    private static int IsoWeekday(DateTime day) => day.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)day.DayOfWeek;

    private static async Task<SlotsChangedIntegrationEvent?> NextProbeAsync(RabbitMqTestClient client, Func<SlotsChangedIntegrationEvent, bool> accept)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < deadline)
        {
            var message = await client.GetMessageAsync(ProbeQueue, TimeSpan.FromSeconds(5));
            if (message is null)
                continue;

            message.RoutingKey.ShouldBe("appointment.slots-changed");
            message.Properties.MessageId.ShouldNotBeNullOrEmpty();
            var payload = JsonSerializer.Deserialize<SlotsChangedIntegrationEvent>(message.Body, IntegrationEventJson.Options)!;
            if (accept(payload))
                return payload;
        }

        return null;
    }

    [Fact]
    public async Task Given_ProjectionEventsOnTheBroker_When_ARuleIsCreated_Then_SlotsChangedIsPublishedAndAnActChangeRepublishesNull()
    {
        var database = await AgendaDatabase.CreateAsync(postgres);
        var names = MessagingTestNames.Create();
        await using var client = await RabbitMqTestClient.ConnectAsync(rabbit.ConnectionString);
        string[] queues = [.. ConsumerQueues, ProbeQueue];
        await client.CleanupAsync(names.Exchange, queues);
        await client.DeclareBoundQueueAsync(names.Exchange, ProbeQueue, "appointment.slots-changed");
        foreach (var (queue, key) in new[]
                 {
                     ("appointment.staff.act-changed", "staff.act-changed"),
                     ("appointment.staff.membership-changed", "staff.membership-changed"),
                     ("appointment.directory.establishment-settings-changed", "directory.establishment-settings-changed"),
                     ("appointment.directory.site-changed", "directory.site-changed")
                 })
            await client.DeclareBoundQueueAsync(names.Exchange, queue, key, ConsumerQueueArguments(queue));

        try
        {
            await using var factory = new AgendaApiFactory(database, rabbit.ConnectionString, names.Exchange);
            using var http = factory.CreateClient();

            var establishment = Guid.NewGuid();
            var professional = Guid.NewGuid();
            var site = Guid.NewGuid();
            var act = Guid.NewGuid();
            var now = DateTime.UtcNow;
            var day = TargetDay();

            await client.PublishRawAsync(names.Exchange, "directory.site-changed", IntegrationEventPayload.Serialize(
                new SiteChangedIntegrationEvent { SiteId = site, Name = "Cabinet", Active = true, EstablishmentId = establishment, OccurredOn = now }), Guid.NewGuid().ToString());
            await client.PublishRawAsync(names.Exchange, "staff.membership-changed", IntegrationEventPayload.Serialize(
                new MembershipChangedIntegrationEvent { MembershipId = Guid.NewGuid(), ProfessionalId = professional, Roles = ["practitioner"], Status = "active", EstablishmentId = establishment, OccurredOn = now }), Guid.NewGuid().ToString());
            await client.PublishRawAsync(names.Exchange, "staff.act-changed", IntegrationEventPayload.Serialize(
                new ActChangedIntegrationEvent { ActId = act, ProfessionalId = professional, Label = "Consultation", DurationMinutes = 30, OnlineBooking = true, EstablishmentId = establishment, OccurredOn = now }), Guid.NewGuid().ToString());
            await client.PublishRawAsync(names.Exchange, "directory.establishment-settings-changed", IntegrationEventPayload.Serialize(
                new EstablishmentSettingsChangedIntegrationEvent
                {
                    Settings = new EstablishmentSettingsPayload { BookingHorizonDays = 60, MinimumNoticeHours = 2, FreeCancellationHours = 24, OnSitePaymentAllowed = true },
                    Version = 1,
                    EstablishmentId = establishment,
                    OccurredOn = now
                }), Guid.NewGuid().ToString());

            await Eventually.AssertAsync(async () =>
            {
                await using var connection = await AgendaDatabase.OpenAsync(database.AdminConnectionString);
                return await AgendaDatabase.ScalarAsync(connection, "SELECT count(*) FROM \"Sites\" WHERE \"Id\" = @s", ("s", site)) == 1
                    && await AgendaDatabase.ScalarAsync(connection, "SELECT count(*) FROM \"EstablishmentPractitioners\" WHERE \"ProfessionalId\" = @p", ("p", professional)) == 1
                    && await AgendaDatabase.ScalarAsync(connection, "SELECT count(*) FROM \"Acts\" WHERE \"Id\" = @a", ("a", act)) == 1
                    && await AgendaDatabase.ScalarAsync(connection, "SELECT count(*) FROM \"BookingSettings\" WHERE \"EstablishmentId\" = @e", ("e", establishment)) == 1;
            }, TimeSpan.FromSeconds(30));

            // Plage créée par l'API : la prochaine disponibilité est publiée par l'outbox puis le processeur, et reçue sur le courtier.
            var created = await http.SendAsAsync(
                AgendaIdentity.Practitioner(professional, establishment), HttpMethod.Post, "/api/v1/availability-rules",
                new { professionalId = professional, siteId = site, weekday = IsoWeekday(day), startTime = "08:00", endTime = "12:00", actIds = new[] { act }, onlineBooking = true }, idempotent: true);
            created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());

            var published = await NextProbeAsync(client, e => e.ProfessionalId == professional);
            published.ShouldNotBeNull("appointment.slots-changed was not published through the outbox and the broker");
            published.SiteId.ShouldBe(site);
            published.NextAvailableAt.ShouldBe(day.AddHours(8));
            published.EstablishmentId.ShouldBe(establishment);

            // Acte rendu non réservable en ligne par un événement du courtier : le consommateur recalcule et la valeur nulle est republiée.
            await client.PublishRawAsync(names.Exchange, "staff.act-changed", IntegrationEventPayload.Serialize(
                new ActChangedIntegrationEvent { ActId = act, ProfessionalId = professional, Label = "Consultation", DurationMinutes = 30, OnlineBooking = false, EstablishmentId = establishment, OccurredOn = now.AddSeconds(5) }), Guid.NewGuid().ToString());

            var cleared = await NextProbeAsync(client, e => e.ProfessionalId == professional && e.NextAvailableAt is null);
            cleared.ShouldNotBeNull("the null value was not republished after the act event");
        }
        finally
        {
            await client.CleanupAsync(names.Exchange, queues);
        }
    }
}
