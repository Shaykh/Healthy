using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Inventory.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Testing.Containers;
using Shouldly;

namespace Healthy.Inventory.IntegrationTests.Api;

/// <summary>
/// Cycle de vie des endpoints Items sur PostgreSQL (itération 03, tâche 6, partie A ; décision D8).
/// L'API est démarrée sans courtier : les événements écrits dans l'outbox ne sont pas publiés (acceptable pour ce scénario).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class ItemsApiTests(PostgreSqlFixture postgres)
{
    private static object NewItem(string itemCode, string category = "Consumables") => new
    {
        itemCode,
        name = "Gants nitrile",
        description = "Boite de 100",
        category,
        quantity = 50m,
        unit = "box",
        minimumQuantity = 10m
    };

    /// <summary>CT-03-002 : création, lecture, liste avec recherche et catégorie, mise à jour, PATCH quantity, suppression puis lecture en 404.</summary>
    [Fact]
    public async Task Given_Receptionist_When_RunningItemLifecycle_Then_EachEndpointReturnsExpectedStatus()
    {
        await using var host = await InventoryApiHost.StartAsync(postgres, Roles.Receptionist);
        var client = host.Client;
        var code = $"ZORG-{Guid.NewGuid():N}";

        var created = await client.PostAsJsonAsync("/api/items", NewItem(code));
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        created.Headers.Location.ShouldNotBeNull();
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        created.Headers.Location!.ToString().ShouldEndWith($"/{id}");

        var read = await client.GetAsync($"/api/items/{id}");
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        var item = await read.Content.ReadFromJsonAsync<JsonElement>();
        item.GetProperty("itemCode").GetString().ShouldBe(code);
        item.GetProperty("quantity").GetDecimal().ShouldBe(50m);
        item.GetProperty("isLowStock").GetBoolean().ShouldBeFalse();

        var list = await client.GetAsync($"/api/items?search={code.ToLowerInvariant()}&category=Consumables&page=1&pageSize=10");
        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        var page = await list.Content.ReadFromJsonAsync<JsonElement>();
        page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ShouldBe([id]);
        page.GetProperty("totalCount").GetInt32().ShouldBe(1);
        page.GetProperty("page").GetInt32().ShouldBe(1);
        page.GetProperty("pageSize").GetInt32().ShouldBe(10);

        var otherCategory = await client.GetFromJsonAsync<JsonElement>($"/api/items?search={code}&category=Equipment");
        otherCategory.GetProperty("totalCount").GetInt32().ShouldBe(0);

        var updated = await client.PutAsJsonAsync($"/api/items/{id}", new
        {
            name = "Gants nitrile taille M",
            description = "Boite de 200",
            category = "Consumables",
            quantity = 60m,
            unit = "box",
            minimumQuantity = 10m
        });
        updated.StatusCode.ShouldBe(HttpStatusCode.OK, await updated.Content.ReadAsStringAsync());
        (await updated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("name").GetString().ShouldBe("Gants nitrile taille M");
        // Relecture : la mise à jour doit être persistée, pas seulement renvoyée par la réponse du PUT.
        var reread = await client.GetFromJsonAsync<JsonElement>($"/api/items/{id}");
        reread.GetProperty("name").GetString().ShouldBe("Gants nitrile taille M");
        reread.GetProperty("quantity").GetDecimal().ShouldBe(60m);

        var adjusted = await client.PatchAsync($"/api/items/{id}/quantity", JsonContent.Create(new { quantityDelta = -55m }));
        adjusted.StatusCode.ShouldBe(HttpStatusCode.OK, await adjusted.Content.ReadAsStringAsync());
        var adjustedBody = await adjusted.Content.ReadFromJsonAsync<JsonElement>();
        adjustedBody.GetProperty("quantity").GetDecimal().ShouldBe(5m);
        adjustedBody.GetProperty("isLowStock").GetBoolean().ShouldBeTrue();

        // La persistance de l'ajustement est vérifiée par Given_AdjustedQuantity_When_GetItem_Then_QuantityIsPersisted (non-régression D9).
        var deleted = await client.DeleteAsync($"/api/items/{id}");
        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var afterDelete = await client.GetAsync($"/api/items/{id}");
        afterDelete.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        afterDelete.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    /// <summary>
    /// Persistance du PATCH <c>quantity</c> : la lecture suivante doit refléter l'ajustement.
    /// Test de non-régression du défaut D9 : <c>AdjustItemQuantityCommandHandler</c> n'appelait pas <c>IUnitOfWork.SaveChangesAsync</c> ;
    /// le PATCH répondait 200 avec la quantité ajustée, mais la modification n'était pas enregistrée.
    /// </summary>
    [Fact]
    public async Task Given_AdjustedQuantity_When_GetItem_Then_QuantityIsPersisted()
    {
        await using var host = await InventoryApiHost.StartAsync(postgres, Roles.Receptionist);
        var created = await host.Client.PostAsJsonAsync("/api/items", NewItem($"ADJ-{Guid.NewGuid():N}"));
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await host.Client.PatchAsync($"/api/items/{id}/quantity", JsonContent.Create(new { quantityDelta = -20m }))).StatusCode.ShouldBe(HttpStatusCode.OK);

        var reread = await host.Client.GetFromJsonAsync<JsonElement>($"/api/items/{id}");

        reread.GetProperty("quantity").GetDecimal().ShouldBe(30m);
    }

    /// <summary>Bornes de pagination : 1 et 100 acceptés ; 0, 101 et page 0 rejetés (le validateur de la requête de liste les contrôle).</summary>
    [Theory]
    [InlineData("page=1&pageSize=1", HttpStatusCode.OK)]
    [InlineData("page=1&pageSize=100", HttpStatusCode.OK)]
    [InlineData("page=1&pageSize=0", HttpStatusCode.BadRequest)]
    [InlineData("page=1&pageSize=101", HttpStatusCode.BadRequest)]
    [InlineData("page=0&pageSize=10", HttpStatusCode.BadRequest)]
    public async Task Given_PaginationParameters_When_GetItems_Then_BoundsAreEnforced(string query, HttpStatusCode expected)
    {
        await using var host = await InventoryApiHost.StartAsync(postgres, Roles.Admin);

        var response = await host.Client.GetAsync($"/api/items?{query}");

        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());
        if (expected == HttpStatusCode.BadRequest)
            response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Given_UnknownId_When_GetItem_Then_404ProblemJson()
    {
        await using var host = await InventoryApiHost.StartAsync(postgres, Roles.Receptionist);

        var response = await host.Client.GetAsync($"/api/items/{Guid.NewGuid()}");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Given_UnknownId_When_PatchQuantity_Then_404ProblemJson()
    {
        await using var host = await InventoryApiHost.StartAsync(postgres, Roles.Receptionist);

        var response = await host.Client.PatchAsync($"/api/items/{Guid.NewGuid()}/quantity", JsonContent.Create(new { quantityDelta = 1m }));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Given_NegativeQuantity_When_CreateItem_Then_400ProblemJson()
    {
        await using var host = await InventoryApiHost.StartAsync(postgres, Roles.Receptionist);

        var response = await host.Client.PostAsJsonAsync("/api/items", new { itemCode = "NEG-1", name = "Gants", category = "Consumables", quantity = -1m, unit = "box", minimumQuantity = 0m });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }
}
