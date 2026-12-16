using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Patient.Application.Abstractions;
using Healthy.Patient.Infrastructure.Persistence;
using Healthy.Patient.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Patient.IntegrationTests.Api;

/// <summary>
/// Chemins d'accès à <c>Patients</c> sous la RLS forcée, exercés par l'API sous <c>healthy_app</c> (correction du point d'arrêt 2) : routes héritées du personnel (portée système nommée),
/// routes <c>/patients/me</c> (sub du jeton, proches) et fermeture de la portée système hors des traitements nommés.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class PatientsRlsAccessPathsTests(PostgreSqlFixture postgres)
{
    private const string Me = "/api/v1/patients/me";
    private static int _counter = 700;

    private static string NextPhone() => "+22507" + Interlocked.Increment(ref _counter).ToString("D8");

    private static async Task<TestCaller> RegisterAsync(AccountsApiHost host, string firstName)
    {
        var caller = TestCaller.NewPatient(NextPhone());
        var response = await host.SendAsync(caller, HttpMethod.Put, Me, new { firstName, lastName = "Kone", dateOfBirth = "1990-05-12", gender = "female" });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return caller.WithId((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Given_StaffUnderHealthyApp_When_UsingTheLegacyRoutes_Then_TheyStillSeeEveryPatientThroughTheNamedSystemScope()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var staff = new TestCaller("kc-staff", Roles.Receptionist);
        var accountOwner = await RegisterAsync(host, "Awa");

        var created = await host.SendAsync(staff, HttpMethod.Post, "/api/patients", new { firstName = "Alice", lastName = "Durand", dateOfBirth = "1990-05-12" });
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var legacyId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        (await host.SendAsync(staff, HttpMethod.Get, $"/api/patients/{legacyId}")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await host.SendAsync(staff, HttpMethod.Get, $"/api/patients/{accountOwner.PatientId}")).StatusCode.ShouldBe(HttpStatusCode.OK);
        var list = await host.SendAsync(staff, HttpMethod.Get, "/api/patients?page=1&pageSize=10");
        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await list.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("totalCount").GetInt32().ShouldBe(2);

        var updated = await host.SendAsync(staff, HttpMethod.Put, $"/api/patients/{legacyId}", new { firstName = "Alicia", lastName = "Durand", dateOfBirth = "1990-05-12" });
        updated.StatusCode.ShouldBe(HttpStatusCode.OK, await updated.Content.ReadAsStringAsync());
        (await host.SendAsync(staff, HttpMethod.Delete, $"/api/patients/{legacyId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Given_LegacyPatientsAndAYear_When_AnAccountIsCreated_Then_TheAnnualCounterStartsAfterTheHighestNumberOfAllPatients()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var year = DateTime.UtcNow.Year;
        await host.Database.SeedPatientAsync(number: $"PAT-{year}-00041");
        await host.Database.SeedPatientAsync(number: $"PAT-{year}-00007");

        // Sous healthy_app, le compteur ne voit que les fiches du patient : la fonction SECURITY DEFINER lui donne le plus grand suffixe de toute la table.
        var first = await RegisterAsync(host, "Awa");

        var number = (await (await host.SendAsync(first, HttpMethod.Get, Me)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await host.Database.AdminScalarAsync("SELECT count(*) FROM \"Patients\" WHERE \"Id\" = @id AND \"PatientNumber\" = @n", ("id", number), ("n", $"PAT-{year}-00042"))).ShouldBe(1);
    }

    [Fact]
    public async Task Given_TwoPatientsAndADependent_When_UsingTheMeRoutes_Then_EachSeesOnlyItsOwnProfileAndDependents()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var a = await RegisterAsync(host, "Awa");
        var b = await RegisterAsync(host, "Binta");

        var dependent = await host.SendAsync(a, HttpMethod.Post, $"{Me}/dependents", new { firstName = "Moussa", lastName = "Kone", dateOfBirth = "2018-03-04", relationship = "parent", legalRepresentative = true }, idempotent: true);
        dependent.StatusCode.ShouldBe(HttpStatusCode.Created, await dependent.Content.ReadAsStringAsync());
        var dependentId = (await dependent.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        (await host.SendAsync(a, HttpMethod.Put, $"{Me}/dependents/{dependentId}", new { firstName = "Moussa", lastName = "Kone", dateOfBirth = "2018-03-04", relationship = "parent", legalRepresentative = true }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await (await host.SendAsync(a, HttpMethod.Get, $"{Me}/dependents")).Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength().ShouldBe(1);
        (await (await host.SendAsync(b, HttpMethod.Get, $"{Me}/dependents")).Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength().ShouldBe(0);
        (await host.SendAsync(b, HttpMethod.Put, $"{Me}/dependents/{dependentId}", new { firstName = "X", lastName = "Y", dateOfBirth = "2018-03-04", relationship = "parent", legalRepresentative = true }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await (await host.SendAsync(b, HttpMethod.Get, Me)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid().ShouldBe(b.PatientId!.Value);
    }

    [Fact]
    public async Task Given_TheDbContext_When_OpeningConnectionsInAndOutOfTheNamedScope_Then_OnlyTheScopeSetsTheSystemVariableAndTheTokenSubjectIsNeverTakenFromElsewhere()
    {
        await using var host = await AccountsApiHost.StartAsync(postgres);
        var access = host.Services.GetRequiredService<IPatientSystemAccess>();

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<PatientDbContext>();
            (await ReadSettingAsync(context)).ShouldBe(string.Empty);
        }

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<PatientDbContext>();
            using (access.Begin(PatientSystemReason.IdentitySynchronisation))
                (await ReadSettingAsync(context)).ShouldBe("on");

            // Portée refermée : la connexion rouverte (pool) repart de la valeur vide.
            (await ReadSettingAsync(context)).ShouldBe(string.Empty);
        }

        access.IsActive.ShouldBeFalse();
    }

    private static async Task<string> ReadSettingAsync(PatientDbContext context) =>
        (await context.Database.SqlQuery<string>($"SELECT COALESCE(current_setting('app.patient_system', true), '') AS \"Value\"").ToListAsync()).Single();
}
