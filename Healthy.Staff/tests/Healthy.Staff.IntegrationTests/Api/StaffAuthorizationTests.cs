using System.Net;
using System.Net.Http.Json;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Testing.Containers;
using Healthy.Staff.IntegrationTests.Infrastructure;
using Shouldly;

namespace Healthy.Staff.IntegrationTests.Api;

/// <summary>
/// Matrice des droits sur Staff (<c>docs/SECURITE.md</c> § 3, POL-004) : 200/201 si le rôle est autorisé, 403 sinon, 401 en anonyme (CT-03-003 et CT-03-004).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class StaffAuthorizationTests(PostgreSqlFixture postgres)
{
    private static object NewStaff() => new { firstName = "Paul", lastName = "Leroy", staffType = 1, role = "Receptionist" };

    [Theory]
    [InlineData(Roles.Admin, HttpStatusCode.OK)]
    [InlineData(Roles.Doctor, HttpStatusCode.OK)]
    [InlineData(Roles.Nurse, HttpStatusCode.OK)]
    [InlineData(Roles.Receptionist, HttpStatusCode.OK)]
    [InlineData(Roles.BillingStaff, HttpStatusCode.Forbidden)]
    [InlineData(Roles.User, HttpStatusCode.Forbidden)]
    public async Task Given_Role_When_GetStaff_Then_StatusMatchesMatrix(string role, HttpStatusCode expected)
    {
        await using var host = await StaffApiHost.StartAsync(postgres, role);

        var response = await host.Client.GetAsync("/api/staff");

        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(Roles.Admin, HttpStatusCode.Created)]
    [InlineData(Roles.Doctor, HttpStatusCode.Created)]
    [InlineData(Roles.Nurse, HttpStatusCode.Created)]
    [InlineData(Roles.Receptionist, HttpStatusCode.Created)]
    [InlineData(Roles.BillingStaff, HttpStatusCode.Forbidden)]
    [InlineData(Roles.User, HttpStatusCode.Forbidden)]
    public async Task Given_Role_When_PostStaff_Then_StatusMatchesMatrix(string role, HttpStatusCode expected)
    {
        await using var host = await StaffApiHost.StartAsync(postgres, role);

        var response = await host.Client.PostAsJsonAsync("/api/staff", NewStaff());

        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Given_Anonymous_When_GetStaff_Then_401()
    {
        await using var host = await StaffApiHost.StartAsync(postgres);

        var response = await host.Client.GetAsync("/api/staff");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Given_Anonymous_When_PostStaff_Then_401()
    {
        await using var host = await StaffApiHost.StartAsync(postgres);

        var response = await host.Client.PostAsJsonAsync("/api/staff", NewStaff());

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
