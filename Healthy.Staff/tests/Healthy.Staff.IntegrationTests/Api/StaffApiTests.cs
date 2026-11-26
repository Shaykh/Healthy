using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Testing.Containers;
using Healthy.Staff.IntegrationTests.Infrastructure;
using Shouldly;

namespace Healthy.Staff.IntegrationTests.Api;

/// <summary>
/// Cycle de vie des endpoints Staff sur PostgreSQL (itération 03, tâche 6, partie A ; décision D8).
/// L'API est démarrée sans courtier : les événements écrits dans l'outbox ne sont pas publiés (acceptable pour ce scénario).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class StaffApiTests(PostgreSqlFixture postgres)
{
    private static object NewStaff(string lastName = "Bernard") => new
    {
        firstName = "Claire",
        lastName,
        staffType = 0,
        role = "Doctor",
        department = "Cardiology",
        specialties = new[] { "Cardiology" },
        schedule = new[] { new { dayOfWeek = 1, startTime = "09:00:00", endTime = "17:00:00" } },
        email = "claire.bernard@example.com",
        phoneNumber = "+33102030407"
    };

    /// <summary>CT-03-002 : création, lecture, liste avec recherche et filtres, mise à jour, suppression puis lecture en 404.</summary>
    [Fact]
    public async Task Given_Receptionist_When_RunningStaffLifecycle_Then_EachEndpointReturnsExpectedStatus()
    {
        await using var host = await StaffApiHost.StartAsync(postgres, Roles.Receptionist);
        var client = host.Client;
        var token = $"Zorglub{Guid.NewGuid():N}";

        var created = await client.PostAsJsonAsync("/api/staff", NewStaff(token));
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        created.Headers.Location.ShouldNotBeNull();
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        created.Headers.Location!.ToString().ShouldEndWith($"/{id}");

        var read = await client.GetAsync($"/api/staff/{id}");
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        var member = await read.Content.ReadFromJsonAsync<JsonElement>();
        member.GetProperty("lastName").GetString().ShouldBe(token);
        member.GetProperty("employeeNumber").GetString().ShouldNotBeNullOrEmpty();
        member.GetProperty("schedule").GetArrayLength().ShouldBe(1);

        var list = await client.GetAsync($"/api/staff?search={token.ToLowerInvariant()}&page=1&pageSize=10");
        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        var page = await list.Content.ReadFromJsonAsync<JsonElement>();
        page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ShouldBe([id]);
        page.GetProperty("totalCount").GetInt32().ShouldBe(1);
        page.GetProperty("page").GetInt32().ShouldBe(1);
        page.GetProperty("pageSize").GetInt32().ShouldBe(10);

        var byType = await client.GetFromJsonAsync<JsonElement>($"/api/staff?search={token}&staffType=1");
        byType.GetProperty("totalCount").GetInt32().ShouldBe(0);
        var byRole = await client.GetFromJsonAsync<JsonElement>($"/api/staff?search={token}&role=Doctor");
        byRole.GetProperty("totalCount").GetInt32().ShouldBe(1);

        var updated = await client.PutAsJsonAsync($"/api/staff/{id}", new
        {
            firstName = "Clara",
            lastName = token,
            staffType = 0,
            role = "Doctor",
            department = "Neurology",
            specialties = new[] { "Neurology" },
            schedule = new[] { new { dayOfWeek = 2, startTime = "08:00:00", endTime = "16:00:00" } },
            email = "clara@example.com",
            phoneNumber = "+33102030408"
        });
        updated.StatusCode.ShouldBe(HttpStatusCode.OK, await updated.Content.ReadAsStringAsync());
        var updatedBody = await updated.Content.ReadFromJsonAsync<JsonElement>();
        updatedBody.GetProperty("firstName").GetString().ShouldBe("Clara");
        updatedBody.GetProperty("department").GetString().ShouldBe("Neurology");
        // Relecture : la mise à jour doit être persistée, pas seulement renvoyée par la réponse du PUT.
        var reread = await client.GetFromJsonAsync<JsonElement>($"/api/staff/{id}");
        reread.GetProperty("firstName").GetString().ShouldBe("Clara");
        reread.GetProperty("department").GetString().ShouldBe("Neurology");

        var deleted = await client.DeleteAsync($"/api/staff/{id}");
        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var afterDelete = await client.GetAsync($"/api/staff/{id}");
        afterDelete.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        afterDelete.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    /// <summary>
    /// Numérotation annuelle concurrente (D21, itération 06) : 10 créations simultanées dans la même année réussissent toutes (201)
    /// et reçoivent des numéros distincts (avant le compteur PostgreSQL, deux créations lisaient le même plus grand numéro
    /// et l'index unique <c>IX_Staff_EmployeeNumber</c> en rejetait une).
    /// </summary>
    [Fact]
    public async Task Given_ConcurrentCreations_When_CreatingInSameYear_Then_AllSucceedWithDistinctNumbers()
    {
        await using var host = await StaffApiHost.StartAsync(postgres, Roles.Receptionist);

        var responses = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(_ => host.Client.PostAsJsonAsync("/api/staff", NewStaff())));

        var numbers = new List<string?>();
        foreach (var response in responses)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
            numbers.Add((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("employeeNumber").GetString());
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
    public async Task Given_PaginationParameters_When_GetStaff_Then_BoundsAreEnforced(string query, HttpStatusCode expected)
    {
        await using var host = await StaffApiHost.StartAsync(postgres, Roles.Admin);

        var response = await host.Client.GetAsync($"/api/staff?{query}");

        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());
        if (expected == HttpStatusCode.BadRequest)
            response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Given_UnknownId_When_GetStaff_Then_404ProblemJson()
    {
        await using var host = await StaffApiHost.StartAsync(postgres, Roles.Receptionist);

        var response = await host.Client.GetAsync($"/api/staff/{Guid.NewGuid()}");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Given_MedicalStaffWithoutDepartment_When_CreateStaff_Then_400ProblemJson()
    {
        await using var host = await StaffApiHost.StartAsync(postgres, Roles.Receptionist);

        var response = await host.Client.PostAsJsonAsync("/api/staff", new { firstName = "Claire", lastName = "Bernard", staffType = 0, role = "Doctor" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    /// <summary>
    /// AN-01 (D19) : après une suppression logique, la création suivante de la même année reçoit un numéro distinct
    /// (l'index unique <c>IX_Staff_EmployeeNumber</c> couvre aussi les lignes supprimées).
    /// </summary>
    [Fact]
    public async Task Given_DeletedStaff_When_CreatingAnotherInSameYear_Then_CreationSucceedsWithDistinctNumber()
    {
        await using var host = await StaffApiHost.StartAsync(postgres, Roles.Receptionist);
        var first = await host.Client.PostAsJsonAsync("/api/staff", NewStaff());
        first.StatusCode.ShouldBe(HttpStatusCode.Created, await first.Content.ReadAsStringAsync());
        var firstBody = await first.Content.ReadFromJsonAsync<JsonElement>();
        (await host.Client.DeleteAsync($"/api/staff/{firstBody.GetProperty("id").GetGuid()}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var second = await host.Client.PostAsJsonAsync("/api/staff", NewStaff());

        second.StatusCode.ShouldBe(HttpStatusCode.Created, await second.Content.ReadAsStringAsync());
        var secondBody = await second.Content.ReadFromJsonAsync<JsonElement>();
        secondBody.GetProperty("employeeNumber").GetString().ShouldNotBe(firstBody.GetProperty("employeeNumber").GetString());
    }

    /// <summary>
    /// AN-07 : <c>staffType</c> est accepté en chaîne (« Medical », « NonMedical », casse libre) comme en entier ; la sortie reste un entier
    /// (contrat existant, Dashboard compris) ; une chaîne inconnue est refusée en 400.
    /// </summary>
    [Theory]
    [InlineData("\"NonMedical\"", 1)]
    [InlineData("\"nonmedical\"", 1)]
    [InlineData("\"Medical\"", 0)]
    [InlineData("1", 1)]
    [InlineData("0", 0)]
    public async Task Given_StaffTypeAsStringOrInteger_When_CreateStaff_Then_201AndStaffTypeSerializedAsInteger(string staffTypeJson, int expected)
    {
        await using var host = await StaffApiHost.StartAsync(postgres, Roles.Receptionist);
        var body = $$"""{"firstName":"Paul","lastName":"Leroy","staffType":{{staffTypeJson}},"role":"Receptionist","department":"Cardiology"}""";

        var response = await host.Client.PostAsync("/api/staff", new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        created.GetProperty("staffType").ValueKind.ShouldBe(JsonValueKind.Number);
        created.GetProperty("staffType").GetInt32().ShouldBe(expected);
    }

    [Fact]
    public async Task Given_UnknownStaffTypeString_When_CreateStaff_Then_400()
    {
        await using var host = await StaffApiHost.StartAsync(postgres, Roles.Receptionist);

        var response = await host.Client.PostAsync("/api/staff", new StringContent(
            """{"firstName":"Paul","lastName":"Leroy","staffType":"Alien","role":"Receptionist"}""", System.Text.Encoding.UTF8, "application/json"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
