using System.Net;
using Healthy.Billing.Infrastructure.Persistence;
using Healthy.Billing.IntegrationTests.Infrastructure;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Messaging;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace Healthy.Billing.IntegrationTests.Api;

/// <summary>
/// Mode d'authentification de développement (itération 03, tâche 3) : l'API Billing démarre en <c>Development</c> sans
/// <c>Authentication:Realms:*:Authority</c>, sur une base PostgreSQL neuve et migrée avant le démarrage de l'hôte.
/// Le schéma de test (<c>TestAuthenticationHandler</c>) n'est volontairement pas utilisé (<see cref="BillingRealAuthenticationApiFactory"/>,
/// <c>UseTestAuthentication</c> à <c>false</c>) : on exerce la configuration réelle de l'API.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class AuthorizationModeTests(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
{
    /// <summary>CT-03-001 : test de non-régression (le défaut 3.1, politiques d'autorisation introuvables, est corrigé par REV-02-003).</summary>
    [Fact]
    public async Task Given_DevelopmentWithoutAuthority_When_GetInvoices_Then_200()
    {
        await using var host = await StartHostAsync(roles: null);

        var response = await host.Client.GetAsync("/api/invoices");

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    /// <summary>CT-03-007 : avec le rôle <c>receptionist</c>, la politique d'autorisation <c>RequireBillingStaff</c> doit refuser l'accès.</summary>
    [Fact]
    public async Task Given_DevelopmentWithReceptionistRole_When_GetInvoices_Then_403()
    {
        await using var host = await StartHostAsync(roles: "receptionist");

        var response = await host.Client.GetAsync("/api/invoices");

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, await response.Content.ReadAsStringAsync());
    }

    /// <summary>CT-03-005 : hors Development, une <c>Authority</c> absente fait échouer le démarrage (D3, lève la réserve de l'itération 02).</summary>
    [Fact]
    public async Task Given_ProductionWithoutAuthority_When_Starting_Then_Throws()
    {
        var names = MessagingTestNames.Create();
        var databaseConnectionString = await postgres.CreateDatabaseAsync("billing_authz_prod_it");
        await using var factory = new BillingRealAuthenticationApiFactory(databaseConnectionString, rabbit.ConnectionString, names.Exchange, "Production");

        var exception = Should.Throw<InvalidOperationException>(() => factory.CreateClient());

        exception.Message.ShouldContain("Authentication:Realms:Professionals:Authority");
    }

    /// <summary>Crée une base migrée et un exchange unique, puis démarre l'API ; <paramref name="roles"/> alimente <c>Authentication:Development:Roles</c> quand il est renseigné.</summary>
    private async Task<ApiHost> StartHostAsync(string? roles)
    {
        var names = MessagingTestNames.Create();
        var databaseConnectionString = await postgres.CreateDatabaseAsync("billing_authz_it");
        await PostgreSqlFixture.MigrateAsync<BillingDbContext>(databaseConnectionString, options => new BillingDbContext(options));

        var factory = new BillingRealAuthenticationApiFactory(databaseConnectionString, rabbit.ConnectionString, names.Exchange);
        WebApplicationFactory<Program> configured = roles is null
            ? factory
            : factory.WithWebHostBuilder(builder => builder.UseSetting("Authentication:Development:Roles", roles));
        return new ApiHost(factory, configured.CreateClient());
    }

    private sealed class ApiHost(BillingRealAuthenticationApiFactory factory, HttpClient client) : IAsyncDisposable
    {
        public HttpClient Client { get; } = client;

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await factory.DisposeAsync();
        }
    }
}
