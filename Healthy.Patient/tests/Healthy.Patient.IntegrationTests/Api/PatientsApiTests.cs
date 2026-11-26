using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Patient.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Testing.Containers;
using Shouldly;

namespace Healthy.Patient.IntegrationTests.Api;

/// <summary>
/// Cycle de vie des endpoints Patients sur PostgreSQL (itération 03, tâche 6, partie A ; décision D8).
/// L'API est démarrée sans courtier : les événements écrits dans l'outbox ne sont pas publiés (acceptable pour ce scénario).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class PatientsApiTests(PostgreSqlFixture postgres)
{
    private static object NewPatient(string lastName = "Durand") => new
    {
        firstName = "Alice",
        lastName,
        dateOfBirth = "1990-05-12",
        email = "alice.durand@example.com",
        phoneNumber = "+33102030405"
    };

    /// <summary>CT-03-002 : création, lecture, liste avec recherche, mise à jour, PATCH last-activity, suppression puis lecture en 404.</summary>
    [Fact]
    public async Task Given_Receptionist_When_RunningPatientLifecycle_Then_EachEndpointReturnsExpectedStatus()
    {
        await using var host = await PatientApiHost.StartAsync(postgres, Roles.Receptionist);
        var client = host.Client;
        var token = $"Zorglub{Guid.NewGuid():N}";

        var created = await client.PostAsJsonAsync("/api/patients", NewPatient(token));
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        created.Headers.Location.ShouldNotBeNull();
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        created.Headers.Location!.ToString().ShouldEndWith($"/{id}");

        var read = await client.GetAsync($"/api/patients/{id}");
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        var patient = await read.Content.ReadFromJsonAsync<JsonElement>();
        patient.GetProperty("lastName").GetString().ShouldBe(token);
        patient.GetProperty("patientNumber").GetString().ShouldNotBeNullOrEmpty();

        var list = await client.GetAsync($"/api/patients?search={token.ToLowerInvariant()}&page=1&pageSize=10");
        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        var page = await list.Content.ReadFromJsonAsync<JsonElement>();
        page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ShouldBe([id]);
        page.GetProperty("totalCount").GetInt32().ShouldBe(1);
        page.GetProperty("page").GetInt32().ShouldBe(1);
        page.GetProperty("pageSize").GetInt32().ShouldBe(10);

        var noMatch = await client.GetFromJsonAsync<JsonElement>("/api/patients?search=introuvable-" + Guid.NewGuid().ToString("N"));
        noMatch.GetProperty("totalCount").GetInt32().ShouldBe(0);

        var updated = await client.PutAsJsonAsync($"/api/patients/{id}", new { firstName = "Alicia", lastName = token, dateOfBirth = "1990-05-12", email = "alicia@example.com", phoneNumber = "+33102030406" });
        updated.StatusCode.ShouldBe(HttpStatusCode.OK, await updated.Content.ReadAsStringAsync());
        (await updated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("firstName").GetString().ShouldBe("Alicia");
        // Relecture : la mise à jour doit être persistée, pas seulement renvoyée par la réponse du PUT.
        (await client.GetFromJsonAsync<JsonElement>($"/api/patients/{id}")).GetProperty("firstName").GetString().ShouldBe("Alicia");

        var activity = await client.PatchAsync($"/api/patients/{id}/last-activity", content: null);
        activity.StatusCode.ShouldBe(HttpStatusCode.OK, await activity.Content.ReadAsStringAsync());
        (await activity.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid().ShouldBe(id);

        var deleted = await client.DeleteAsync($"/api/patients/{id}");
        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var afterDelete = await client.GetAsync($"/api/patients/{id}");
        afterDelete.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        afterDelete.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    /// <summary>
    /// Persistance du PATCH <c>last-activity</c> : la lecture suivante doit renvoyer une date postérieure à celle de la création.
    /// Test de non-régression du défaut D9 : <c>UpdateLastActivityDateCommandHandler</c> n'appelait pas <c>IUnitOfWork.SaveChangesAsync</c> ;
    /// le PATCH répondait 200 avec la nouvelle date, mais elle n'était pas enregistrée.
    /// </summary>
    [Fact]
    public async Task Given_PatchedLastActivity_When_GetPatient_Then_DateIsPersisted()
    {
        await using var host = await PatientApiHost.StartAsync(postgres, Roles.Receptionist);
        var created = await host.Client.PostAsJsonAsync("/api/patients", NewPatient());
        var createdBody = await created.Content.ReadFromJsonAsync<JsonElement>();
        var id = createdBody.GetProperty("id").GetGuid();
        var createdDate = createdBody.GetProperty("lastActivityDate").GetDateTimeOffset();
        await Task.Delay(100);
        (await host.Client.PatchAsync($"/api/patients/{id}/last-activity", content: null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var reread = await host.Client.GetFromJsonAsync<JsonElement>($"/api/patients/{id}");

        reread.GetProperty("lastActivityDate").GetDateTimeOffset().ShouldBeGreaterThan(createdDate);
    }

    /// <summary>
    /// AN-01 (D19) : après une suppression logique, la création suivante de la même année reçoit un numéro distinct
    /// (l'index unique <c>IX_Patients_PatientNumber</c> couvre aussi les lignes supprimées).
    /// </summary>
    [Fact]
    public async Task Given_DeletedPatient_When_CreatingAnotherInSameYear_Then_CreationSucceedsWithDistinctNumber()
    {
        await using var host = await PatientApiHost.StartAsync(postgres, Roles.Receptionist);
        var first = await host.Client.PostAsJsonAsync("/api/patients", NewPatient());
        first.StatusCode.ShouldBe(HttpStatusCode.Created, await first.Content.ReadAsStringAsync());
        var firstBody = await first.Content.ReadFromJsonAsync<JsonElement>();
        (await host.Client.DeleteAsync($"/api/patients/{firstBody.GetProperty("id").GetGuid()}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var second = await host.Client.PostAsJsonAsync("/api/patients", NewPatient());

        second.StatusCode.ShouldBe(HttpStatusCode.Created, await second.Content.ReadAsStringAsync());
        var secondBody = await second.Content.ReadFromJsonAsync<JsonElement>();
        secondBody.GetProperty("patientNumber").GetString().ShouldNotBe(firstBody.GetProperty("patientNumber").GetString());
    }

    /// <summary>
    /// Numérotation annuelle concurrente (D21, itération 06) : 10 créations simultanées dans la même année réussissent toutes (201)
    /// et reçoivent des numéros distincts (avant le compteur PostgreSQL, deux créations lisaient le même plus grand numéro
    /// et l'index unique <c>IX_Patients_PatientNumber</c> en rejetait une).
    /// </summary>
    [Fact]
    public async Task Given_ConcurrentCreations_When_CreatingInSameYear_Then_AllSucceedWithDistinctNumbers()
    {
        await using var host = await PatientApiHost.StartAsync(postgres, Roles.Receptionist);

        var responses = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(_ => host.Client.PostAsJsonAsync("/api/patients", NewPatient())));

        var numbers = new List<string?>();
        foreach (var response in responses)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
            numbers.Add((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("patientNumber").GetString());
        }

        numbers.Distinct().Count().ShouldBe(10);
    }

    /// <summary>Bornes de pagination : 1 et 100 acceptés ; 0, 101 et page 0 rejetés (le validateur de la requête de liste les contrôle).</summary>
    [Theory]
    [InlineData("page=1&pageSize=1", HttpStatusCode.OK)]
    [InlineData("page=1&pageSize=100", HttpStatusCode.OK)]
    [InlineData("page=1&pageSize=0", HttpStatusCode.BadRequest)]
    [InlineData("page=1&pageSize=101", HttpStatusCode.BadRequest)]
    [InlineData("page=0&pageSize=10", HttpStatusCode.BadRequest)]
    public async Task Given_PaginationParameters_When_GetPatients_Then_BoundsAreEnforced(string query, HttpStatusCode expected)
    {
        await using var host = await PatientApiHost.StartAsync(postgres, Roles.Admin);

        var response = await host.Client.GetAsync($"/api/patients?{query}");

        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());
        if (expected == HttpStatusCode.BadRequest)
            response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Given_UnknownId_When_GetPatient_Then_404ProblemJson()
    {
        await using var host = await PatientApiHost.StartAsync(postgres, Roles.Receptionist);

        var response = await host.Client.GetAsync($"/api/patients/{Guid.NewGuid()}");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Given_UnknownId_When_PatchLastActivity_Then_404ProblemJson()
    {
        await using var host = await PatientApiHost.StartAsync(postgres, Roles.Receptionist);

        var response = await host.Client.PatchAsync($"/api/patients/{Guid.NewGuid()}/last-activity", content: null);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Given_MissingFirstName_When_CreatePatient_Then_400ProblemJson()
    {
        await using var host = await PatientApiHost.StartAsync(postgres, Roles.Receptionist);

        var response = await host.Client.PostAsJsonAsync("/api/patients", new { firstName = "", lastName = "Durand", dateOfBirth = "1990-05-12" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }
}
