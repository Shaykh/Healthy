using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Messaging;
using Shouldly;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Outbox;

/// <summary>
/// Outbox multi-instance (itération 01, défaut 1.6) : deux processeurs sur la même base ne doivent publier chaque ligne qu'une fois.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class OutboxProcessorConcurrencyTests(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
{
    private const int RowCount = 200;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(90);
    private static readonly TimeSpan QuietPeriod = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Défaut 1.6 : 200 lignes, deux instances démarrées ensemble. Chaque publication est ralentie de 10 ms pour que les deux lots
    /// (limités à 100 lignes par <c>OutboxProcessorOptions.MaxBatchSize</c>, même avec <c>BatchSize = 200</c>) se chevauchent à coup sûr.
    /// Après une période de calme, la file doit contenir exactement 200 messages, de 200 <c>MessageId</c> distincts.
    /// Aujourd'hui, rien ne verrouille les lignes : chacune est publiée par les deux instances.
    /// </summary>
    [Fact]
    public async Task Given_TwoProcessors_When_ProcessingSameOutbox_Then_EachMessagePublishedOnce()
    {
        var names = MessagingTestNames.Create();
        var connectionString = await postgres.CreateDatabaseAsync("outbox_concurrency");
        await OutboxTestData.EnsureSchemaAsync(connectionString);
        await OutboxTestData.SeedAsync(connectionString, names, RowCount);

        var configuration = names.ToConfiguration(rabbit.ConnectionString);
        var options = new OutboxProcessorOptions { BatchSize = RowCount, IntervalSeconds = 1 };
        async Task SlowPublicationAsync(System.Reflection.MethodInfo method, object?[] _)
        {
            if (method.Name == nameof(IMessagePublisher.PublishJsonAsync))
                await Task.Delay(10);
        }

        await using var first = OutboxProcessorInstance.Create(connectionString, configuration, options, publisherHook: SlowPublicationAsync);
        await using var second = OutboxProcessorInstance.Create(connectionString, configuration, options, publisherHook: SlowPublicationAsync);
        await using var client = await RabbitMqTestClient.ConnectAsync(rabbit.ConnectionString);
        try
        {
            await client.DeclareBoundQueueAsync(names.Exchange, names.Queue, names.RoutingKey);
            await Task.WhenAll(first.StartAsync(), second.StartAsync());

            var received = new List<ReceivedMessage>();
            var deadline = DateTime.UtcNow + Timeout;
            while (received.Count < RowCount && DateTime.UtcNow < deadline)
            {
                var message = await client.GetMessageAsync(names.Queue, TimeSpan.FromSeconds(1));
                if (message is not null)
                    received.Add(message);
            }

            // Période de calme, puis vidage de la file : des doublons éventuels arrivent après les 200 premiers messages.
            await Task.Delay(QuietPeriod);
            ReceivedMessage? extra;
            while ((extra = await client.GetMessageAsync(names.Queue, TimeSpan.FromMilliseconds(500))) is not null)
                received.Add(extra);

            received.Count.ShouldBe(RowCount, "each outbox row must be published exactly once across the two processors (defect 1.6)");
            received.Select(m => m.Properties.MessageId).Distinct().Count().ShouldBe(RowCount);
        }
        finally
        {
            await first.StopAsync();
            await second.StopAsync();
            await client.CleanupAsync(names.Exchange, names.Queue);
        }
    }
}
