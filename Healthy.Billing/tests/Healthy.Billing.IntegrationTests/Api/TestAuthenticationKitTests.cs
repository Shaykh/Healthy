using System.Net;
using Healthy.Billing.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Messaging;
using Healthy.Shared.Testing.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;

namespace Healthy.Billing.IntegrationTests.Api;

/// <summary>
/// Tests du kit d'API partagé (itération 03, tâche 5) : <c>ApiFactoryBase</c>, <c>TestAuthenticationHandler</c> et <c>WithRoles</c>, exercés sur l'API Billing
/// (aucun projet de tests existant n'embarque une API réelle sans en créer un ; Billing.IntegrationTests est le plus adapté).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class TestAuthenticationKitTests(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
{
    private async Task<BillingApiFactory> CreateFactoryAsync(bool withBroker = true)
    {
        var names = MessagingTestNames.Create();
        var databaseConnectionString = await postgres.CreateDatabaseAsync("billing_kit_it");
        // Pas de migration explicite : la fabrique migre elle-même avant le premier démarrage de l'hôte.
        return withBroker
            ? new BillingApiFactory(databaseConnectionString, rabbit.ConnectionString, names.Exchange)
            : new NoBrokerBillingApiFactory(databaseConnectionString);
    }

    [Fact]
    public async Task Given_NoRolesHeader_When_GetInvoices_Then_401()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/invoices");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(new[] { Roles.BillingStaff }, HttpStatusCode.OK)]
    [InlineData(new[] { Roles.Admin }, HttpStatusCode.OK)]
    [InlineData(new[] { Roles.Receptionist, Roles.BillingStaff }, HttpStatusCode.OK)]
    [InlineData(new[] { Roles.Receptionist }, HttpStatusCode.Forbidden)]
    [InlineData(new[] { Roles.User }, HttpStatusCode.Forbidden)]
    public async Task Given_RolesHeader_When_GetInvoices_Then_StatusMatchesPolicy(string[] roles, HttpStatusCode expected)
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient().WithRoles(roles);

        var response = await client.GetAsync("/api/invoices");

        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public void Given_NoRole_When_WithRoles_Then_Throws()
    {
        using var client = new HttpClient();

        Should.Throw<ArgumentException>(() => client.WithRoles());
    }

    [Fact]
    public async Task Given_WithRolesCalledTwice_When_GetInvoices_Then_LastRolesWin()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient().WithRoles(Roles.Receptionist).WithRoles(Roles.BillingStaff);

        var response = await client.GetAsync("/api/invoices");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Given_NoBrokerConnectionString_When_Starting_Then_MessagingHostedServicesAreRemoved()
    {
        await using var factory = await CreateFactoryAsync(withBroker: false);
        using var client = factory.CreateClient().WithRoles(Roles.BillingStaff);

        var response = await client.GetAsync("/api/invoices");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var hosted = factory.Services.GetServices<IHostedService>().Select(s => s.GetType().Name).ToList();
        hosted.ShouldNotContain("OutboxProcessorHostedService");
        hosted.ShouldNotContain("RabbitMQIntegrationEventConsumerHost");
        hosted.ShouldNotContain("ProcessedMessagePurgeHostedService");
    }

    [Fact]
    public async Task Given_BrokerConnectionString_When_Starting_Then_MessagingHostedServicesArePresent()
    {
        await using var factory = await CreateFactoryAsync();
        using var client = factory.CreateClient().WithRoles(Roles.BillingStaff);

        var response = await client.GetAsync("/api/invoices");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var hosted = factory.Services.GetServices<IHostedService>().Select(s => s.GetType().Name).ToList();
        hosted.ShouldContain("OutboxProcessorHostedService");
        hosted.ShouldContain("RabbitMQIntegrationEventConsumerHost");
        hosted.ShouldContain("ProcessedMessagePurgeHostedService");
    }

    [Theory]
    [InlineData("")]
    [InlineData("healthy.exchange")]
    public void Given_BrokerWithoutUniqueExchange_When_CreatingFactory_Then_Throws(string exchange)
    {
        Should.Throw<ArgumentException>(() => new BillingApiFactory("Host=unused", "amqp://guest:guest@localhost:5672/", exchange));
    }

    [Fact]
    public async Task Given_AuthorityConfigured_When_UsingTestScheme_Then_RolesHeaderDrivesAuthorization()
    {
        await using var baseFactory = await CreateFactoryAsync();
        // Authority factice : aucune métadonnée OIDC n'est chargée tant que le schéma Test traite la requête.
        await using var factory = baseFactory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Authentication:Realms:Professionals:Authority", "http://keycloak.invalid/realms/healthy");
            builder.UseSetting("Authentication:RequireHttpsMetadata", "false");
        });

        using var anonymous = factory.CreateClient();
        (await anonymous.GetAsync("/api/invoices")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        using var billing = factory.CreateClient().WithRoles(Roles.BillingStaff);
        (await billing.GetAsync("/api/invoices")).StatusCode.ShouldBe(HttpStatusCode.OK);

        using var receptionist = factory.CreateClient().WithRoles(Roles.Receptionist);
        (await receptionist.GetAsync("/api/invoices")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    /// <summary>Fabrique Billing sans courtier : <c>ConnectionStrings:RabbitMQ</c> absent.</summary>
    private sealed class NoBrokerBillingApiFactory(string postgresConnectionString)
        : BillingApiFactory(postgresConnectionString, string.Empty, string.Empty);
}
