using System.Net;
using System.Net.Http.Json;
using Healthy.Inventory.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Testing.Containers;
using Shouldly;

namespace Healthy.Inventory.IntegrationTests.Api;

/// <summary>
/// Matrice des droits sur Items (<c>docs/SECURITE.md</c> § 3, POL-004) : 200/201 si le rôle est autorisé, 403 sinon, 401 en anonyme (CT-03-003 et CT-03-004).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class ItemsAuthorizationTests(PostgreSqlFixture postgres)
{
    private static object NewItem() => new { itemCode = $"AUTHZ-{Guid.NewGuid():N}", name = "Gants", category = "Consumables", quantity = 5m, unit = "box", minimumQuantity = 1m };

    [Theory]
    [InlineData(Roles.Admin, HttpStatusCode.OK)]
    [InlineData(Roles.Doctor, HttpStatusCode.OK)]
    [InlineData(Roles.Nurse, HttpStatusCode.OK)]
    [InlineData(Roles.Receptionist, HttpStatusCode.OK)]
    [InlineData(Roles.BillingStaff, HttpStatusCode.Forbidden)]
    [InlineData(Roles.User, HttpStatusCode.Forbidden)]
    public async Task Given_Role_When_GetItems_Then_StatusMatchesMatrix(string role, HttpStatusCode expected)
    {
        await using var host = await InventoryApiHost.StartAsync(postgres, role);

        var response = await host.Client.GetAsync("/api/items");

        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(Roles.Admin, HttpStatusCode.Created)]
    [InlineData(Roles.Doctor, HttpStatusCode.Created)]
    [InlineData(Roles.Nurse, HttpStatusCode.Created)]
    [InlineData(Roles.Receptionist, HttpStatusCode.Created)]
    [InlineData(Roles.BillingStaff, HttpStatusCode.Forbidden)]
    [InlineData(Roles.User, HttpStatusCode.Forbidden)]
    public async Task Given_Role_When_PostItem_Then_StatusMatchesMatrix(string role, HttpStatusCode expected)
    {
        await using var host = await InventoryApiHost.StartAsync(postgres, role);

        var response = await host.Client.PostAsJsonAsync("/api/items", NewItem());

        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Given_Anonymous_When_GetItems_Then_401()
    {
        await using var host = await InventoryApiHost.StartAsync(postgres);

        var response = await host.Client.GetAsync("/api/items");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Given_Anonymous_When_PostItem_Then_401()
    {
        await using var host = await InventoryApiHost.StartAsync(postgres);

        var response = await host.Client.PostAsJsonAsync("/api/items", NewItem());

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
