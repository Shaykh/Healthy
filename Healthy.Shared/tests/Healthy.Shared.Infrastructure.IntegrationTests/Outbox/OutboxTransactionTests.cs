using Healthy.Shared.Infrastructure.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Shouldly;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Outbox;

/// <summary>
/// Caractérisation de l'outbox transactionnelle (plan de travail 5.B.4) : l'écriture dans l'outbox partage la transaction
/// des données. Ce n'est pas un défaut : le test est **vert dès l'écriture** et protège cette garantie contre la régression.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class OutboxTransactionTests(PostgreSqlFixture postgres)
{
    /// <summary>Exchange lu par <c>EfCoreOutboxWriter</c> (D8) : valeur de test, jamais <c>healthy.exchange</c>.</summary>
    private static readonly IConfiguration OutboxConfiguration = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["RabbitMQ:ExchangeName"] = "outbox.transaction.test" })
        .Build();

    [Fact]
    public async Task Given_RolledBackTransaction_When_EnqueuingOutboxMessage_Then_NoOutboxRow()
    {
        var connectionString = await postgres.CreateDatabaseAsync("outbox_transaction");
        await OutboxTestData.EnsureSchemaAsync(connectionString);

        await using (var context = new TestMessagingDbContext(OutboxTestData.Options(connectionString)))
        {
            var writer = OutboxWriterTestSupport.CreateWriter(context, OutboxConfiguration);

            // Transaction annulée : aucune ligne ne doit subsister, même après un SaveChanges.
            await using (var rolledBack = await context.Database.BeginTransactionAsync())
            {
                await writer.EnqueueAsync("rolled.back", "SomeEvent", "{\"a\":1}");
                await context.SaveChangesAsync();
                await rolledBack.RollbackAsync();
            }

            // Témoin : une transaction validée persiste bien sa ligne (le test n'est pas trivialement vert).
            await using (var committed = await context.Database.BeginTransactionAsync())
            {
                await writer.EnqueueAsync("committed", "SomeEvent", "{\"a\":2}");
                await context.SaveChangesAsync();
                await committed.CommitAsync();
            }
        }

        await using var verification = new TestMessagingDbContext(OutboxTestData.Options(connectionString));
        var routingKeys = await verification.OutboxMessages.AsNoTracking().Select(m => m.RoutingKey).ToListAsync();
        routingKeys.ShouldNotContain("rolled.back", "a rolled back transaction must leave no outbox row");
        routingKeys.ShouldBe(["committed"]);
    }
}
