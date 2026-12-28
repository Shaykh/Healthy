using Healthy.Appointment.Application.DomainEvents.Handlers;
using Healthy.Appointment.Domain.Events;
using Healthy.Appointment.Infrastructure.Persistence;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Appointment.Infrastructure.Tests.Outbox;

/// <summary>
/// Défaut 1.9 (itération 01, décision D8) : l'exchange écrit dans l'outbox par un handler producteur réel est celui de la
/// configuration (<c>RabbitMQ:ExchangeName</c>), et non un littéral. Le handler et <c>EfCoreOutboxWriter</c> sont résolus par
/// un conteneur de services, sans appel direct au constructeur de <c>EfCoreOutboxWriter</c> : le test compile avant et après le changement de signature.
/// </summary>
public class ProducerExchangeConfigurationTests
{
    [Fact]
    public async Task Given_ConfiguredExchange_When_AppointmentCancelledEventIsHandled_Then_OutboxRowUsesConfiguredExchange()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["RabbitMQ:ExchangeName"] = "test.exchange" })
            .Build();
        var databaseName = Guid.NewGuid().ToString();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddDbContext<AppointmentDbContext>(options => options
            .UseInMemoryDatabase(databaseName)
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
        services.AddScoped<IHasOutbox>(sp => sp.GetRequiredService<AppointmentDbContext>());
        services.AddCorrelationId();
        services.AddEstablishmentContextInfrastructure();
        services.AddScoped<IOutboxWriter, EfCoreOutboxWriter>();
        services.AddScoped<AppointmentCancelledEventHandler>();
        await using var provider = services.BuildServiceProvider();

        await using (var scope = provider.CreateAsyncScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<AppointmentCancelledEventHandler>();
            var domainEvent = new AppointmentCancelledEvent(Guid.NewGuid(), "RV-ABC234", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow.AddDays(1), DateTime.UtcNow.AddDays(1).AddMinutes(30), "patient", DateTime.UtcNow);

            await handler.HandleAsync(domainEvent, CancellationToken.None);
            await scope.ServiceProvider.GetRequiredService<AppointmentDbContext>().SaveChangesAsync();
        }

        await using var verificationScope = provider.CreateAsyncScope();
        var row = await verificationScope.ServiceProvider.GetRequiredService<AppointmentDbContext>()
            .OutboxMessages.AsNoTracking().SingleAsync();
        row.Exchange.ShouldBe("test.exchange");
        row.RoutingKey.ShouldBe("appointment.cancelled.v2");
    }
}
