using Healthy.Patient.Application.DomainEvents.Handlers;
using Healthy.Patient.Domain.Events;
using Healthy.Patient.Infrastructure.Persistence;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Patient.Infrastructure.Tests.Outbox;

/// <summary>
/// Défaut 1.9 (itération 01, décision D8) : l'exchange écrit dans l'outbox par un handler producteur réel est celui de la
/// configuration (<c>RabbitMQ:ExchangeName</c>), et non un littéral. Le handler et <c>EfCoreOutboxWriter</c> sont résolus par
/// un conteneur de services, sans appel direct au constructeur de <c>EfCoreOutboxWriter</c> : le test compile avant et après le changement de signature.
/// </summary>
public class ProducerExchangeConfigurationTests
{
    [Fact]
    public async Task Given_ConfiguredExchange_When_PatientCreatedEventIsHandled_Then_OutboxRowUsesConfiguredExchange()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["RabbitMQ:ExchangeName"] = "test.exchange" })
            .Build();
        var databaseName = Guid.NewGuid().ToString();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddDbContext<PatientDbContext>(options => options
            .UseInMemoryDatabase(databaseName)
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
        services.AddScoped<IHasOutbox>(sp => sp.GetRequiredService<PatientDbContext>());
        services.AddCorrelationId();
        services.AddEstablishmentContextInfrastructure();
        services.AddScoped<IOutboxWriter, EfCoreOutboxWriter>();
        services.AddScoped<PatientCreatedEventHandler>();
        await using var provider = services.BuildServiceProvider();

        await using (var scope = provider.CreateAsyncScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<PatientCreatedEventHandler>();
            var domainEvent = new PatientCreatedEvent(Guid.NewGuid(), "Ada", "Lovelace", new DateOnly(1990, 1, 1), "ada@example.com", "0102030405");

            await handler.HandleAsync(domainEvent, CancellationToken.None);
            await scope.ServiceProvider.GetRequiredService<PatientDbContext>().SaveChangesAsync();
        }

        await using var verificationScope = provider.CreateAsyncScope();
        var row = await verificationScope.ServiceProvider.GetRequiredService<PatientDbContext>()
            .OutboxMessages.AsNoTracking().SingleAsync();
        row.Exchange.ShouldBe("test.exchange");
        row.RoutingKey.ShouldBe("patient.created");
    }
}
