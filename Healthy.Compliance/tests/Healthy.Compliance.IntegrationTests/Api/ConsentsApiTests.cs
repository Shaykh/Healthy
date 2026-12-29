using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Compliance.IntegrationTests.Infrastructure;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Messaging;
using Npgsql;
using Shouldly;
using static Healthy.Compliance.IntegrationTests.Infrastructure.ComplianceTestSupport;

namespace Healthy.Compliance.IntegrationTests.Api;

/// <summary>
/// Consentements (itération 13, D4) sur PostgreSQL : l'API tourne sous <c>healthy_app</c> (soumis à la RLS <c>patient_isolation</c>), le schéma est migré sous
/// <c>healthy_migrator</c>. Couvre l'octroi, le retrait avec historique, la version en vigueur, l'isolation entre deux patients (RLS et 404), le représentant légal
/// et l'aidant (projection <c>guardianships</c> alimentée par événement, CT-13-008), les événements de l'outbox et la conservation après <c>patient.account-deleted</c>.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class ConsentsApiTests(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    private sealed record Started(ComplianceApiFactory Factory, string Admin, string App);

    private async Task<Started> StartAsync(string? rabbitConnection = null, string? exchange = null)
    {
        var admin = await postgres.CreateDatabaseAsync("compliance_consents_it");
        var app = PostgreSqlFixture.ToAppConnectionString(admin);
        var factory = new ComplianceApiFactory(
            app, rabbitConnection ?? string.Empty, exchange ?? string.Empty, migrationConnectionString: PostgreSqlFixture.ToMigratorConnectionString(admin));
        await factory.MigrateDatabaseAsync();
        return new Started(factory, admin, app);
    }

    private static HttpRequestMessage Grant(string kind, string version, Guid? patientId = null)
    {
        var body = patientId is null ? new { kind, version } : (object)new { kind, version, patientId };
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/consents") { Content = JsonContent.Create(body) };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        return request;
    }

    private static async Task GrantRequiredAsync(HttpClient client, Guid? patientId = null)
    {
        (await client.SendAsync(Grant("terms_of_use", "2026-12", patientId))).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await client.SendAsync(Grant("data_processing", "2026-12", patientId))).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    private static async Task SeedGuardianshipAsync(string admin, Guid dependent, Guid guardian, string kind)
    {
        await using var connection = new NpgsqlConnection(admin);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "INSERT INTO guardianships (dependent_patient_id, guardian_patient_id, guardian_kind, last_event_at) VALUES (@d, @g, @k, now())", connection);
        command.Parameters.AddWithValue("d", dependent);
        command.Parameters.AddWithValue("g", guardian);
        command.Parameters.AddWithValue("k", kind);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Les textes en vigueur sont servis sans authentification (POL-100) : les deux natures de l'inscription, version 2026-12.</summary>
    [Fact]
    public async Task Given_NoAuthentication_When_GettingRequirements_Then_CurrentTextsAreServed()
    {
        var started = await StartAsync();
        await using var _ = started.Factory;

        var response = await started.Factory.CreateClient().GetAsync("/api/v1/consents/requirements");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var items = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items").EnumerateArray().ToList();
        items.Select(i => i.GetProperty("kind").GetString()).ShouldBe(["terms_of_use", "data_processing"]);
        items.ShouldAllBe(i => i.GetProperty("version").GetString() == "2026-12" && i.GetProperty("required").GetBoolean() && i.GetProperty("text").GetString()!.Length > 50);
    }

    /// <summary>Octroi des deux consentements : <c>consentsComplete</c>, deux événements <c>compliance.consent-granted</c> sans autre donnée que les identifiants.</summary>
    [Fact]
    public async Task Given_PatientGrantsBothConsents_When_Listing_Then_CompleteAndEventsInOutbox()
    {
        var started = await StartAsync();
        await using var _ = started.Factory;
        var patient = Guid.NewGuid();
        var client = started.Factory.CreateClient().AsPatient(patient);

        await GrantRequiredAsync(client);

        var list = await (await client.GetAsync("/api/v1/consents/me")).Content.ReadFromJsonAsync<JsonElement>();
        list.GetProperty("patientId").GetGuid().ShouldBe(patient);
        list.GetProperty("consentsComplete").GetBoolean().ShouldBeTrue();
        list.GetProperty("items").GetArrayLength().ShouldBe(2);
        (await ScalarAsync<long>(started.Admin, "SELECT count(*) FROM \"OutboxMessages\" WHERE \"RoutingKey\" = 'compliance.consent-granted'")).ShouldBe(2);
        var payload = await ScalarAsync<string>(started.Admin, "SELECT \"PayloadJson\" FROM \"OutboxMessages\" WHERE \"RoutingKey\" = 'compliance.consent-granted' LIMIT 1");
        payload.ShouldContain(patient.ToString());
        payload.ShouldContain("2026-12");
    }

    /// <summary>Version autre que celle en vigueur, nature inconnue : <c>400</c> avec un code stable, rien d'écrit.</summary>
    [Theory]
    [InlineData("terms_of_use", "2020-01", "compliance.unknown_consent_version")]
    [InlineData("marketing", "2026-12", "compliance.unknown_consent_version")]
    public async Task Given_VersionNotInForce_When_Granting_Then_BadRequestWithStableCode(string kind, string version, string code)
    {
        var started = await StartAsync();
        await using var _ = started.Factory;
        var client = started.Factory.CreateClient().AsPatient(Guid.NewGuid());

        var response = await client.SendAsync(Grant(kind, version));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldContain(code);
        (await ScalarAsync<long>(started.Admin, "SELECT count(*) FROM consents")).ShouldBe(0);
    }

    /// <summary>Retrait puis rétablissement (US-005) : la ligne retirée est conservée, une nouvelle ligne est créée, <c>consentsComplete</c> suit.</summary>
    [Fact]
    public async Task Given_RevokedConsent_When_GrantedAgain_Then_HistoryKeptAndNewActiveRow()
    {
        var started = await StartAsync();
        await using var _ = started.Factory;
        var client = started.Factory.CreateClient().AsPatient(Guid.NewGuid());
        await GrantRequiredAsync(client);
        var first = await (await client.GetAsync("/api/v1/consents/me")).Content.ReadFromJsonAsync<JsonElement>();
        var termsId = first.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("kind").GetString() == "terms_of_use").GetProperty("id").GetGuid();

        var revoked = await client.PostAsync($"/api/v1/consents/{termsId}/revoke", null);

        revoked.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await revoked.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("revokedAt").ValueKind.ShouldBe(JsonValueKind.String);
        var afterRevoke = await (await client.GetAsync("/api/v1/consents/me")).Content.ReadFromJsonAsync<JsonElement>();
        afterRevoke.GetProperty("consentsComplete").GetBoolean().ShouldBeFalse();
        afterRevoke.GetProperty("items").GetArrayLength().ShouldBe(2);

        (await client.SendAsync(Grant("terms_of_use", "2026-12"))).StatusCode.ShouldBe(HttpStatusCode.Created);

        var afterGrant = await (await client.GetAsync("/api/v1/consents/me")).Content.ReadFromJsonAsync<JsonElement>();
        afterGrant.GetProperty("consentsComplete").GetBoolean().ShouldBeTrue();
        afterGrant.GetProperty("items").GetArrayLength().ShouldBe(3);
        (await ScalarAsync<long>(started.Admin, "SELECT count(*) FROM \"OutboxMessages\" WHERE \"RoutingKey\" = 'compliance.consent-revoked'")).ShouldBe(1);
    }

    /// <summary>
    /// Isolation entre deux patients (RLS) : l'autre patient ne voit ni ne retire le consentement (404), et sous le rôle applicatif la base elle-même
    /// ne renvoie aucune ligne sans le contexte <c>app.patient_id</c> du propriétaire.
    /// </summary>
    [Fact]
    public async Task Given_ConsentOfAnotherPatient_When_ReadingOrRevoking_Then_NotFoundAndRlsHidesTheRow()
    {
        var started = await StartAsync();
        await using var _ = started.Factory;
        var owner = Guid.NewGuid();
        var other = Guid.NewGuid();
        var ownerClient = started.Factory.CreateClient().AsPatient(owner);
        await GrantRequiredAsync(ownerClient);
        var consentId = (await (await ownerClient.GetAsync("/api/v1/consents/me")).Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("items")[0].GetProperty("id").GetGuid();
        var otherClient = started.Factory.CreateClient().AsPatient(other);

        (await otherClient.GetAsync($"/api/v1/consents/me?patientId={owner}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await otherClient.PostAsync($"/api/v1/consents/{consentId}/revoke", null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var own = await (await otherClient.GetAsync("/api/v1/consents/me")).Content.ReadFromJsonAsync<JsonElement>();
        own.GetProperty("items").GetArrayLength().ShouldBe(0);

        await using var app = new NpgsqlConnection(started.App);
        await app.OpenAsync();
        // La connexion vient du pool partagé avec l'API : sa variable de session peut garder le contexte d'une requête précédente, on la vide (contexte absent).
        await using (var noContext = new NpgsqlCommand("SELECT set_config('app.patient_id', '', false); SELECT count(*) FROM consents", app))
        {
            await using var reader = await noContext.ExecuteReaderAsync();
            await reader.NextResultAsync();
            await reader.ReadAsync();
            reader.GetInt64(0).ShouldBe(0);
        }

        await using (var otherContext = new NpgsqlCommand($"SELECT set_config('app.patient_id', '{other}', false); SELECT count(*) FROM consents", app))
        {
            await using var reader = await otherContext.ExecuteReaderAsync();
            await reader.NextResultAsync();
            await reader.ReadAsync();
            reader.GetInt64(0).ShouldBe(0);
        }

        await using (var ownerContext = new NpgsqlCommand($"SELECT set_config('app.patient_id', '{owner}', false); SELECT count(*) FROM consents", app))
        {
            await using var reader = await ownerContext.ExecuteReaderAsync();
            await reader.NextResultAsync();
            await reader.ReadAsync();
            reader.GetInt64(0).ShouldBe(2);
        }
    }

    /// <summary>Représentant légal : accorde et retire pour la personne à charge ; aidant : lit mais reçoit <c>403</c> ; un tiers reçoit <c>404</c> (US-004 critère 3).</summary>
    [Fact]
    public async Task Given_LegalRepresentativeAndCaregiver_When_ActingForTheDependent_Then_OnlyTheRepresentativeCanWrite()
    {
        var started = await StartAsync();
        await using var _ = started.Factory;
        var child = Guid.NewGuid();
        var representative = Guid.NewGuid();
        var caregiver = Guid.NewGuid();
        await SeedGuardianshipAsync(started.Admin, child, representative, "legal_representative");
        await SeedGuardianshipAsync(started.Admin, child, caregiver, "caregiver");
        var representativeClient = started.Factory.CreateClient().AsPatient(representative);
        var caregiverClient = started.Factory.CreateClient().AsPatient(caregiver);
        var stranger = started.Factory.CreateClient().AsPatient(Guid.NewGuid());

        await GrantRequiredAsync(representativeClient, child);

        var asCaregiver = await caregiverClient.GetAsync($"/api/v1/consents/me?patientId={child}");
        asCaregiver.StatusCode.ShouldBe(HttpStatusCode.OK);
        var list = await asCaregiver.Content.ReadFromJsonAsync<JsonElement>();
        list.GetProperty("consentsComplete").GetBoolean().ShouldBeTrue();
        list.GetProperty("items")[0].GetProperty("grantedByPatientId").GetGuid().ShouldBe(representative);
        var consentId = list.GetProperty("items")[0].GetProperty("id").GetGuid();

        var denied = await caregiverClient.SendAsync(Grant("data_processing", "2026-12", child));
        denied.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await denied.Content.ReadAsStringAsync()).ShouldContain("compliance.consent_requires_legal_representative");
        (await caregiverClient.PostAsync($"/api/v1/consents/{consentId}/revoke", null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await stranger.GetAsync($"/api/v1/consents/me?patientId={child}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await stranger.SendAsync(Grant("data_processing", "2026-12", child))).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await representativeClient.PostAsync($"/api/v1/consents/{consentId}/revoke", null)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    /// <summary>
    /// La projection <c>guardianships</c> est alimentée par les événements <c>patient.dependent-*</c> (D5) : après <c>dependent-added</c> le représentant légal peut
    /// accorder, après <c>dependent-removed</c> il est hors portée (404) ; livrer deux fois ne change rien.
    /// </summary>
    [Fact]
    public async Task Given_DependentEvents_When_Consumed_Then_GuardianshipDrivesTheAccess()
    {
        var names = MessagingTestNames.Create();
        await using var client = await RabbitMqTestClient.ConnectAsync(rabbit.ConnectionString);
        using var management = new RabbitMqManagementClient(rabbit.ManagementUri, rabbit.ConnectionString);
        var queues = new[]
        {
            "compliance.patient.dependent-added", "compliance.patient.dependent-guardian-added", "compliance.patient.dependent-updated", "compliance.patient.dependent-removed",
            "compliance.staff.admin-action-recorded", "compliance.directory.admin-action-recorded", "compliance.patient.admin-action-recorded",
            "compliance.payment.admin-action-recorded", "compliance.appointment.admin-action-recorded"
        };
        await client.CleanupAsync(names.Exchange, queues);
        var started = await StartAsync(rabbit.ConnectionString, names.Exchange);
        await using var _ = started.Factory;
        var child = Guid.NewGuid();
        var parent = Guid.NewGuid();
        var http = started.Factory.CreateClient().AsPatient(parent);
        try
        {
            var added = new DependentAddedIntegrationEvent
            {
                DependentPatientId = child,
                GuardianPatientId = parent,
                Relationship = "parent",
                LegalRepresentative = true,
                GuardianKind = "legal_representative",
                Producer = "patient",
                OccurredOn = DateTime.UtcNow.AddSeconds(-10)
            };
            await client.PublishRawAsync(names.Exchange, "patient.dependent-added", IntegrationEventPayload.Serialize(added), Guid.NewGuid().ToString());
            await client.PublishRawAsync(names.Exchange, "patient.dependent-added", IntegrationEventPayload.Serialize(added), Guid.NewGuid().ToString());
            await management.WaitForAcknowledgementAsync("compliance.patient.dependent-added", Timeout, expectedAcks: 2);

            (await ScalarAsync<long>(started.Admin, "SELECT count(*) FROM guardianships WHERE removed_at IS NULL")).ShouldBe(1);
            (await http.SendAsync(Grant("terms_of_use", "2026-12", child))).StatusCode.ShouldBe(HttpStatusCode.Created);

            var removed = new DependentRemovedIntegrationEvent
            {
                DependentPatientId = child,
                GuardianPatientId = parent,
                RemovedAt = DateTime.UtcNow,
                Producer = "patient",
                OccurredOn = DateTime.UtcNow
            };
            await client.PublishRawAsync(names.Exchange, "patient.dependent-removed", IntegrationEventPayload.Serialize(removed), Guid.NewGuid().ToString());
            await management.WaitForAcknowledgementAsync("compliance.patient.dependent-removed", Timeout, expectedAcks: 1);

            (await http.SendAsync(Grant("data_processing", "2026-12", child))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }
        finally
        {
            await client.CleanupAsync(names.Exchange, queues);
        }
    }

    /// <summary>
    /// <c>patient.account-deleted</c> n'est pas consommé par Compliance : les consentements sont conservés comme preuve (RG-007). L'événement publié sur l'exchange
    /// ne retire aucune ligne et l'historique reste lisible.
    /// </summary>
    [Fact]
    public async Task Given_AccountDeletedEvent_When_Published_Then_ConsentsAreKept()
    {
        var names = MessagingTestNames.Create();
        await using var rabbitClient = await RabbitMqTestClient.ConnectAsync(rabbit.ConnectionString);
        await rabbitClient.CleanupAsync(names.Exchange, "compliance.patient.admin-action-recorded");
        var started = await StartAsync(rabbit.ConnectionString, names.Exchange);
        await using var _ = started.Factory;
        var patient = Guid.NewGuid();
        var http = started.Factory.CreateClient().AsPatient(patient);
        await GrantRequiredAsync(http);

        await rabbitClient.PublishRawAsync(
            names.Exchange, "patient.account-deleted",
            IntegrationEventPayload.Serialize(new PatientAccountDeletedIntegrationEvent { PatientId = patient, Producer = "patient" }), Guid.NewGuid().ToString());
        await Task.Delay(TimeSpan.FromSeconds(2));

        (await ScalarAsync<long>(started.Admin, "SELECT count(*) FROM consents WHERE patient_id = @p", ("p", patient))).ShouldBe(2);
        (await http.GetAsync("/api/v1/consents/me")).StatusCode.ShouldBe(HttpStatusCode.OK);
        await rabbitClient.CleanupAsync(names.Exchange, "compliance.patient.admin-action-recorded");
    }
}
