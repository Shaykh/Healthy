using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Appointment.IntegrationTests.Agenda;
using Healthy.Appointment.IntegrationTests.Infrastructure;
using Healthy.Shared.Testing.Containers;
using Npgsql;
using Shouldly;

namespace Healthy.Appointment.IntegrationTests.Booking;

/// <summary>
/// Vue <c>support_patient_appointments</c> (D16, CT-17-019 et 020) : colonnes figées, lecture à travers les établissements par le rôle système seul, route de l'assistance et audit.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class SupportAppointmentsViewTests(PostgreSqlFixture postgres) : IAsyncLifetime
{
    private AgendaDatabase _database = null!;
    private AgendaApiFactory _factory = null!;
    private HttpClient _client = null!;
    private readonly Guid _patient = Guid.NewGuid();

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
        // Une base par test : les connexions gardées en réserve épuiseraient le serveur de la collection.
        NpgsqlConnection.ClearAllPools();
    }

    private async Task InsertAsync(string code, Guid patient, DateTime start)
    {
        await using var admin = new NpgsqlConnection(_database.AdminConnectionString);
        await admin.OpenAsync();
        await using var command = admin.CreateCommand();
        command.CommandText = """
            INSERT INTO "Appointments" ("Id", "Code", "EstablishmentId", "ProfessionalId", "SiteId", "ActId", "PatientId", "BookedByPatientId", "Start", "End", "Status",
                "PaymentMode", "Kind", "AmountXof", "ActLabel", "ProfessionalDisplayName", "SiteName", "CancellationReason", "CancellableFreeUntil", "CreatedAt", "UpdatedAt")
            VALUES (gen_random_uuid(), @code, gen_random_uuid(), gen_random_uuid(), gen_random_uuid(), gen_random_uuid(), @patient, @patient, @start, @start + interval '30 minutes', 'cancelled',
                'on_site', 'first', 5000, 'Acte confidentiel', 'Dr Koffi', 'Cabinet', 'motif confidentiel', @start, @start, @start)
            """;
        command.Parameters.AddWithValue("code", code);
        command.Parameters.AddWithValue("patient", patient);
        command.Parameters.AddWithValue("start", start);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<HttpResponseMessage> AsAsync(string role, string url)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("X-Test-Sub", "kc-" + role);
        request.Headers.Add("X-Test-Roles", role);
        return await _client.SendAsync(request);
    }

    private string Url(Guid patient, string query = "") => $"/api/v1/support/accounts/{patient}/appointments{query}";

    [Fact]
    public async Task Given_TheView_When_ReadingItsColumns_Then_TheyAreExactlyTheOnesOfTheSupport()
    {
        await using var admin = new NpgsqlConnection(_database.AdminConnectionString);
        await admin.OpenAsync();
        await using var command = admin.CreateCommand();
        command.CommandText = "SELECT string_agg(column_name, ',' ORDER BY ordinal_position) FROM information_schema.columns WHERE table_name = 'support_patient_appointments'";

        (await command.ExecuteScalarAsync()).ShouldBe("PatientId,Code,Start,ProfessionalDisplayName,SiteName,Status");
    }

    [Fact]
    public async Task Given_TheSystemRole_When_ReachingBeyondTheView_Then_Refused()
    {
        await using var system = new NpgsqlConnection(_database.SystemConnectionString);
        await system.OpenAsync();
        var forbidden = new[] { "CancellationReason", "ActLabel", "Kind", "AmountXof", "EstablishmentId" }
            .Select(column => $"SELECT \"{column}\" FROM \"Appointments\"")
            .Append("UPDATE support_patient_appointments SET \"Status\" = 'confirmed'");

        foreach (var sql in forbidden)
        {
            await using var command = system.CreateCommand();
            command.CommandText = sql;

            (await Should.ThrowAsync<PostgresException>(() => command.ExecuteNonQueryAsync())).SqlState.ShouldBe("42501", sql);
        }
    }

    [Fact]
    public async Task Given_AppointmentsInTwoEstablishments_When_SupportLists_Then_AllOfThemMostRecentFirstWithoutActNorReason()
    {
        await InsertAsync("RV-OLD", _patient, new DateTime(2027, 3, 1, 8, 0, 0, DateTimeKind.Utc));
        await InsertAsync("RV-NEW", _patient, new DateTime(2027, 4, 1, 8, 0, 0, DateTimeKind.Utc));
        await InsertAsync("RV-OTHER", Guid.NewGuid(), new DateTime(2027, 5, 1, 8, 0, 0, DateTimeKind.Utc));

        var response = await AsAsync("support", Url(_patient));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain("confidentiel");
        var body = JsonSerializer.Deserialize<JsonElement>(text);
        body.GetProperty("totalCount").GetInt32().ShouldBe(2);
        body.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("code").GetString()).ShouldBe(["RV-NEW", "RV-OLD"]);
        body.GetProperty("items")[0].EnumerateObject().Select(p => p.Name).ShouldBe(["code", "start", "professionalDisplayName", "siteName", "status"]);

        await using var admin = new NpgsqlConnection(_database.AdminConnectionString);
        await admin.OpenAsync();
        await using var command = admin.CreateCommand();
        command.CommandText = "SELECT count(*) FROM \"OutboxMessages\" WHERE \"RoutingKey\" = 'appointment.admin-action-recorded'";
        (await command.ExecuteScalarAsync()).ShouldBe(1L);
    }

    [Fact]
    public async Task Given_AnUnknownAccount_When_SupportLists_Then_404_AndOtherRolesAreForbidden()
    {
        var response = await AsAsync("support", Url(_patient));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("appointment.patient_not_found");
        (await AsAsync("professional", Url(_patient))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await AsAsync("patient", Url(_patient))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
