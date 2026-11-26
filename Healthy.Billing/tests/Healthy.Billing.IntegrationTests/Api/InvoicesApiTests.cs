using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Healthy.Billing.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Testing.Containers;
using Shouldly;

namespace Healthy.Billing.IntegrationTests.Api;

/// <summary>
/// Cycle de vie des endpoints Invoices sur PostgreSQL (itération 03, tâche 6, partie A ; décision D8).
/// L'API est démarrée sans courtier : les événements écrits dans l'outbox ne sont pas publiés (acceptable pour ce scénario).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class InvoicesApiTests(PostgreSqlFixture postgres)
{
    private static readonly Guid PatientId = Guid.NewGuid();

    /// <summary>CT-03-002 : création, lecture, liste filtrée, mise à jour, suppression puis lecture en 404.</summary>
    [Fact]
    public async Task Given_BillingStaff_When_RunningInvoiceLifecycle_Then_EachEndpointReturnsExpectedStatus()
    {
        await using var host = await BillingApiHost.StartAsync(postgres, Roles.BillingStaff);
        var client = host.Client;

        var created = await client.PostAsJsonAsync("/api/invoices", new { patientId = PatientId, status = 0, amount = 100.5m, currency = "USD", description = "Consultation" });
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        created.Headers.Location.ShouldNotBeNull();
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        created.Headers.Location!.ToString().ShouldEndWith($"/{id}");

        var read = await client.GetAsync($"/api/invoices/{id}");
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        var invoice = await read.Content.ReadFromJsonAsync<JsonElement>();
        invoice.GetProperty("amount").GetDecimal().ShouldBe(100.5m);
        invoice.GetProperty("patientId").GetGuid().ShouldBe(PatientId);

        // L'endpoint n'expose pas de recherche textuelle : filtres patientId et status.
        var list = await client.GetAsync($"/api/invoices?patientId={PatientId}&status=0&page=1&pageSize=10");
        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        var page = await list.Content.ReadFromJsonAsync<JsonElement>();
        page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ShouldContain(id);
        page.GetProperty("page").GetInt32().ShouldBe(1);
        page.GetProperty("pageSize").GetInt32().ShouldBe(10);
        page.GetProperty("totalCount").GetInt32().ShouldBe(1);

        var otherStatus = await client.GetFromJsonAsync<JsonElement>($"/api/invoices?patientId={PatientId}&status=2");
        otherStatus.GetProperty("totalCount").GetInt32().ShouldBe(0);

        var updated = await client.PutAsJsonAsync($"/api/invoices/{id}", new { status = 1, amount = 200m, currency = "USD", description = "Consultation + examens" });
        updated.StatusCode.ShouldBe(HttpStatusCode.OK, await updated.Content.ReadAsStringAsync());
        var updatedBody = await updated.Content.ReadFromJsonAsync<JsonElement>();
        updatedBody.GetProperty("amount").GetDecimal().ShouldBe(200m);
        // Relecture : la mise à jour doit être persistée, pas seulement renvoyée par la réponse du PUT.
        (await client.GetFromJsonAsync<JsonElement>($"/api/invoices/{id}")).GetProperty("amount").GetDecimal().ShouldBe(200m);

        var deleted = await client.DeleteAsync($"/api/invoices/{id}");
        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var readAfterDelete = await client.GetAsync($"/api/invoices/{id}");
        readAfterDelete.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        readAfterDelete.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    /// <summary>
    /// Lecture après suppression : 404 en <c>application/problem+json</c>, attendu par le plan (tâche 6, étape 1).
    /// Test de non-régression du défaut D9 (<c>DeleteInvoiceCommandHandler</c> n'appelait pas <c>IUnitOfWork.SaveChangesAsync</c>, la suppression logique n'était pas persistée) ; il recoupe la fin du cycle de vie mais reste volontairement isolé.
    /// </summary>
    [Fact]
    public async Task Given_DeletedInvoice_When_GetById_Then_404ProblemJson()
    {
        await using var host = await BillingApiHost.StartAsync(postgres, Roles.BillingStaff);
        var created = await host.Client.PostAsJsonAsync("/api/invoices", new { patientId = PatientId, status = 0, amount = 10m, currency = "USD" });
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        (await host.Client.DeleteAsync($"/api/invoices/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var afterDelete = await host.Client.GetAsync($"/api/invoices/{id}");

        afterDelete.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        afterDelete.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    /// <summary>
    /// AN-01 (D19) : après une suppression logique, la création suivante de la même année reçoit un numéro distinct
    /// (l'index unique <c>IX_Invoices_InvoiceNumber</c> couvre aussi les lignes supprimées ; avant le correctif, la création échouait sur cet index unique).
    /// </summary>
    [Fact]
    public async Task Given_DeletedInvoice_When_CreatingAnotherInSameYear_Then_CreationSucceedsWithDistinctNumber()
    {
        await using var host = await BillingApiHost.StartAsync(postgres, Roles.BillingStaff);
        var first = await host.Client.PostAsJsonAsync("/api/invoices", new { patientId = PatientId, status = 0, amount = 10m, currency = "USD" });
        first.StatusCode.ShouldBe(HttpStatusCode.Created, await first.Content.ReadAsStringAsync());
        var firstBody = await first.Content.ReadFromJsonAsync<JsonElement>();
        (await host.Client.DeleteAsync($"/api/invoices/{firstBody.GetProperty("id").GetGuid()}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var second = await host.Client.PostAsJsonAsync("/api/invoices", new { patientId = PatientId, status = 0, amount = 20m, currency = "USD" });

        second.StatusCode.ShouldBe(HttpStatusCode.Created, await second.Content.ReadAsStringAsync());
        var secondBody = await second.Content.ReadFromJsonAsync<JsonElement>();
        secondBody.GetProperty("invoiceNumber").GetString().ShouldNotBe(firstBody.GetProperty("invoiceNumber").GetString());
    }

    /// <summary>
    /// Numérotation annuelle concurrente (D21, itération 06) : 10 créations simultanées dans la même année réussissent toutes (201)
    /// et reçoivent des numéros distincts (avant le compteur PostgreSQL, deux créations lisaient le même plus grand numéro
    /// et l'index unique <c>IX_Invoices_InvoiceNumber</c> en rejetait une).
    /// </summary>
    [Fact]
    public async Task Given_ConcurrentCreations_When_CreatingInSameYear_Then_AllSucceedWithDistinctNumbers()
    {
        await using var host = await BillingApiHost.StartAsync(postgres, Roles.BillingStaff);

        var responses = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(_ => host.Client.PostAsJsonAsync("/api/invoices", new { patientId = PatientId, status = 0, amount = 10m, currency = "USD" })));

        var numbers = new List<string?>();
        foreach (var response in responses)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
            numbers.Add((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("invoiceNumber").GetString());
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
    public async Task Given_PaginationParameters_When_GetInvoices_Then_BoundsAreEnforced(string query, HttpStatusCode expected)
    {
        await using var host = await BillingApiHost.StartAsync(postgres, Roles.Admin);

        var response = await host.Client.GetAsync($"/api/invoices?{query}");

        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());
        if (expected == HttpStatusCode.BadRequest)
            response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Given_UnknownId_When_GetInvoice_Then_404ProblemJson()
    {
        await using var host = await BillingApiHost.StartAsync(postgres, Roles.BillingStaff);

        var response = await host.Client.GetAsync($"/api/invoices/{Guid.NewGuid()}");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Given_NegativeAmount_When_CreateInvoice_Then_400ProblemJson()
    {
        await using var host = await BillingApiHost.StartAsync(postgres, Roles.BillingStaff);

        var response = await host.Client.PostAsJsonAsync("/api/invoices", new { patientId = PatientId, status = 0, amount = -1m, currency = "USD" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    /// <summary>7.5, AN-03, D20 : un montant XOF avec décimales est rejeté (400), jamais arrondi.</summary>
    [Fact]
    public async Task Given_XofAmountWithDecimals_When_CreateInvoice_Then_400ProblemJson()
    {
        await using var host = await BillingApiHost.StartAsync(postgres, Roles.BillingStaff);

        var response = await host.Client.PostAsJsonAsync("/api/invoices", new { patientId = PatientId, status = 0, amount = 100.5m, currency = "XOF" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync());
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    /// <summary>7.5, AN-03, D19 : une facture créée sans devise est en XOF ; un montant XOF entier est accepté.</summary>
    [Fact]
    public async Task Given_NoCurrency_When_CreateInvoice_Then_CurrencyIsXof()
    {
        await using var host = await BillingApiHost.StartAsync(postgres, Roles.BillingStaff);

        var created = await host.Client.PostAsJsonAsync("/api/invoices", new { patientId = PatientId, status = 0, amount = 5000m });

        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("currency").GetString().ShouldBe("XOF");
    }

    /// <summary>7.5, D20 : un montant XOF avec décimales est aussi rejeté à la mise à jour ; les autres devises gardent leurs décimales.</summary>
    [Fact]
    public async Task Given_ExistingInvoice_When_UpdateWithXofDecimals_Then_400AndUsdDecimalsAccepted()
    {
        await using var host = await BillingApiHost.StartAsync(postgres, Roles.BillingStaff);
        var created = await host.Client.PostAsJsonAsync("/api/invoices", new { patientId = PatientId, status = 0, amount = 10m, currency = "USD" });
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var rejected = await host.Client.PutAsJsonAsync($"/api/invoices/{id}", new { status = 0, amount = 10.5m, currency = "XOF" });
        var accepted = await host.Client.PutAsJsonAsync($"/api/invoices/{id}", new { status = 0, amount = 10.55m, currency = "USD" });

        rejected.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        accepted.StatusCode.ShouldBe(HttpStatusCode.OK, await accepted.Content.ReadAsStringAsync());
    }
}
