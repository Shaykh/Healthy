using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.MedicalRecords.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Testing.Containers;
using Shouldly;

namespace Healthy.MedicalRecords.IntegrationTests.Api;

/// <summary>
/// Cycle de vie des endpoints MedicalRecords sur PostgreSQL (itération 03, tâche 6, partie B ; décision D8).
/// L'API est démarrée sans courtier : les événements écrits dans l'outbox ne sont pas publiés (acceptable pour ce scénario).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class MedicalRecordsApiTests(PostgreSqlFixture postgres)
{
    private static object NewRecord(Guid patientId, string recordType = "Consultation") => new
    {
        patientId,
        recordType,
        title = "Consultation de suivi",
        content = "RAS",
        recordDate = "2026-11-01T09:00:00Z"
    };

    /// <summary>CT-03-002 : création, lecture par id et par patient, mise à jour, suppression.</summary>
    [Fact]
    public async Task Given_Doctor_When_RunningRecordLifecycle_Then_EachEndpointReturnsExpectedStatus()
    {
        await using var host = await MedicalRecordsApiHost.StartAsync(postgres, Roles.Doctor);
        var client = host.Client;
        var patientId = Guid.NewGuid();

        var created = await client.PostAsJsonAsync("/api/medicalrecords", NewRecord(patientId));
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        created.Headers.Location.ShouldNotBeNull();
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        created.Headers.Location!.ToString().ShouldEndWith($"/{id}");

        var read = await client.GetAsync($"/api/medicalrecords/{id}");
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        var record = await read.Content.ReadFromJsonAsync<JsonElement>();
        record.GetProperty("patientId").GetGuid().ShouldBe(patientId);
        record.GetProperty("title").GetString().ShouldBe("Consultation de suivi");

        var byPatient = await client.GetAsync($"/api/medicalrecords/patient/{patientId}?page=1&pageSize=10");
        byPatient.StatusCode.ShouldBe(HttpStatusCode.OK);
        var page = await byPatient.Content.ReadFromJsonAsync<JsonElement>();
        page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ShouldContain(id);
        page.GetProperty("totalCount").GetInt32().ShouldBe(1);

        var otherType = await client.GetFromJsonAsync<JsonElement>($"/api/medicalrecords/patient/{patientId}?recordType=Imaging");
        otherType.GetProperty("totalCount").GetInt32().ShouldBe(0);

        var updated = await client.PutAsJsonAsync($"/api/medicalrecords/{id}", new { title = "Titre révisé", content = "Contenu révisé", recordDate = "2026-11-02T09:00:00Z" });
        updated.StatusCode.ShouldBe(HttpStatusCode.OK, await updated.Content.ReadAsStringAsync());
        (await updated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString().ShouldBe("Titre révisé");
        (await client.GetFromJsonAsync<JsonElement>($"/api/medicalrecords/{id}")).GetProperty("title").GetString().ShouldBe("Titre révisé");

        var deleted = await client.DeleteAsync($"/api/medicalrecords/{id}");
        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var afterDelete = await client.GetAsync($"/api/medicalrecords/{id}");
        afterDelete.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        afterDelete.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    /// <summary>
    /// Lecture après suppression : 404 en <c>application/problem+json</c> (tâche 6, étape 1).
    /// Non-régression D9 étendue : <c>DeleteMedicalRecordCommandHandler</c> n'appelait pas <c>IUnitOfWork.SaveChangesAsync</c> (et le repository ne sauvegarde pas) ;
    /// le DELETE répondait 204 mais la suppression logique n'était pas persistée.
    /// </summary>
    [Fact]
    public async Task Given_DeletedRecord_When_GetById_Then_404ProblemJson()
    {
        await using var host = await MedicalRecordsApiHost.StartAsync(postgres, Roles.Doctor);
        var created = await host.Client.PostAsJsonAsync("/api/medicalrecords", NewRecord(Guid.NewGuid()));
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await host.Client.DeleteAsync($"/api/medicalrecords/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var afterDelete = await host.Client.GetAsync($"/api/medicalrecords/{id}");

        afterDelete.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        afterDelete.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    /// <summary>Bornes de pagination de la lecture par patient : 1 et 100 acceptés ; 0, 101 et page 0 rejetés.</summary>
    [Theory]
    [InlineData("page=1&pageSize=1", HttpStatusCode.OK)]
    [InlineData("page=1&pageSize=100", HttpStatusCode.OK)]
    [InlineData("page=1&pageSize=0", HttpStatusCode.BadRequest)]
    [InlineData("page=1&pageSize=101", HttpStatusCode.BadRequest)]
    [InlineData("page=0&pageSize=10", HttpStatusCode.BadRequest)]
    public async Task Given_PaginationParameters_When_GetRecordsByPatient_Then_BoundsAreEnforced(string query, HttpStatusCode expected)
    {
        await using var host = await MedicalRecordsApiHost.StartAsync(postgres, Roles.Admin);

        var response = await host.Client.GetAsync($"/api/medicalrecords/patient/{Guid.NewGuid()}?{query}");

        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());
        if (expected == HttpStatusCode.BadRequest)
            response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Given_UnknownId_When_GetRecord_Then_404ProblemJson()
    {
        await using var host = await MedicalRecordsApiHost.StartAsync(postgres, Roles.Doctor);

        var response = await host.Client.GetAsync($"/api/medicalrecords/{Guid.NewGuid()}");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Given_EmptyTitle_When_CreateRecord_Then_400ProblemJson()
    {
        await using var host = await MedicalRecordsApiHost.StartAsync(postgres, Roles.Doctor);

        var response = await host.Client.PostAsJsonAsync("/api/medicalrecords", new { patientId = Guid.NewGuid(), recordType = "Consultation", title = "", content = "x", recordDate = "2026-11-01T09:00:00Z" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }
}
