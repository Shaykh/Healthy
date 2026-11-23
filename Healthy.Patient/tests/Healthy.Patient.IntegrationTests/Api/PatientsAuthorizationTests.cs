using System.Net;
using System.Net.Http.Json;
using Healthy.Patient.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Testing.Containers;
using Shouldly;

namespace Healthy.Patient.IntegrationTests.Api;

/// <summary>
/// Matrice des droits sur Patients (<c>docs/SECURITE.md</c> § 3, POL-004) : 200/201 si le rôle est autorisé, 403 sinon, 401 en anonyme (CT-03-003 et CT-03-004).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class PatientsAuthorizationTests(PostgreSqlFixture postgres)
{
    private static object NewPatient() => new { firstName = "Alice", lastName = "Durand", dateOfBirth = "1990-05-12" };

    [Theory]
    [InlineData(Roles.Admin, HttpStatusCode.OK)]
    [InlineData(Roles.Doctor, HttpStatusCode.OK)]
    [InlineData(Roles.Nurse, HttpStatusCode.OK)]
    [InlineData(Roles.Receptionist, HttpStatusCode.OK)]
    [InlineData(Roles.BillingStaff, HttpStatusCode.Forbidden)]
    [InlineData(Roles.User, HttpStatusCode.Forbidden)]
    public async Task Given_Role_When_GetPatients_Then_StatusMatchesMatrix(string role, HttpStatusCode expected)
    {
        await using var host = await PatientApiHost.StartAsync(postgres, role);

        var response = await host.Client.GetAsync("/api/patients");

        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(Roles.Admin, HttpStatusCode.Created)]
    [InlineData(Roles.Doctor, HttpStatusCode.Created)]
    [InlineData(Roles.Nurse, HttpStatusCode.Created)]
    [InlineData(Roles.Receptionist, HttpStatusCode.Created)]
    [InlineData(Roles.BillingStaff, HttpStatusCode.Forbidden)]
    [InlineData(Roles.User, HttpStatusCode.Forbidden)]
    public async Task Given_Role_When_PostPatient_Then_StatusMatchesMatrix(string role, HttpStatusCode expected)
    {
        await using var host = await PatientApiHost.StartAsync(postgres, role);

        var response = await host.Client.PostAsJsonAsync("/api/patients", NewPatient());

        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Given_Anonymous_When_GetPatients_Then_401()
    {
        await using var host = await PatientApiHost.StartAsync(postgres);

        var response = await host.Client.GetAsync("/api/patients");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Given_Anonymous_When_PostPatient_Then_401()
    {
        await using var host = await PatientApiHost.StartAsync(postgres);

        var response = await host.Client.PostAsJsonAsync("/api/patients", NewPatient());

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
