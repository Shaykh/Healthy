using System.Net;
using System.Net.Http.Json;
using Healthy.Billing.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Testing.Containers;
using Shouldly;

namespace Healthy.Billing.IntegrationTests.Api;

/// <summary>
/// Matrice des droits sur Invoices (<c>docs/SECURITE.md</c> § 3, POL-003) : 200/201 si le rôle est autorisé, 403 sinon, 401 en anonyme (CT-03-003 et CT-03-004).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class InvoicesAuthorizationTests(PostgreSqlFixture postgres)
{
    private static object NewInvoice() => new { patientId = Guid.NewGuid(), status = 0, amount = 10m, currency = "USD" };

    [Theory]
    [InlineData(Roles.Admin, HttpStatusCode.OK)]
    [InlineData(Roles.Doctor, HttpStatusCode.Forbidden)]
    [InlineData(Roles.Nurse, HttpStatusCode.Forbidden)]
    [InlineData(Roles.Receptionist, HttpStatusCode.Forbidden)]
    [InlineData(Roles.BillingStaff, HttpStatusCode.OK)]
    [InlineData(Roles.User, HttpStatusCode.Forbidden)]
    public async Task Given_Role_When_GetInvoices_Then_StatusMatchesMatrix(string role, HttpStatusCode expected)
    {
        await using var host = await BillingApiHost.StartAsync(postgres, role);

        var response = await host.Client.GetAsync("/api/invoices");

        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(Roles.Admin, HttpStatusCode.Created)]
    [InlineData(Roles.Doctor, HttpStatusCode.Forbidden)]
    [InlineData(Roles.Nurse, HttpStatusCode.Forbidden)]
    [InlineData(Roles.Receptionist, HttpStatusCode.Forbidden)]
    [InlineData(Roles.BillingStaff, HttpStatusCode.Created)]
    [InlineData(Roles.User, HttpStatusCode.Forbidden)]
    public async Task Given_Role_When_PostInvoice_Then_StatusMatchesMatrix(string role, HttpStatusCode expected)
    {
        await using var host = await BillingApiHost.StartAsync(postgres, role);

        var response = await host.Client.PostAsJsonAsync("/api/invoices", NewInvoice());

        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Given_Anonymous_When_GetInvoices_Then_401()
    {
        await using var host = await BillingApiHost.StartAsync(postgres);

        var response = await host.Client.GetAsync("/api/invoices");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Given_Anonymous_When_PostInvoice_Then_401()
    {
        await using var host = await BillingApiHost.StartAsync(postgres);

        var response = await host.Client.PostAsJsonAsync("/api/invoices", NewInvoice());

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
