using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.Testing;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Messaging;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using Shouldly;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Messaging;

/// <summary>
/// Tests de fiabilité de la publication (itération 01, défauts 1.1 et 1.2) : l'outbox publie avec un <c>MessageId</c> stable et ne marque
/// « traitée » que les lignes confirmées par le courtier. Chaque test utilise des noms RabbitMQ uniques et supprime ce qu'il crée.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class PublisherReliabilityTests(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Défaut 1.1 : une ligne publiée deux fois (la première marque « traitée » échoue, la ligne est reprise) doit porter le même
    /// <c>MessageId</c> AMQP, égal à l'<c>Id</c> de la ligne, sans quoi le consommateur ne peut pas dédupliquer.
    /// </summary>
    [Fact]
    public async Task Given_OutboxMessage_When_PublishedTwice_Then_MessageIdIsIdentical()
    {
        var names = MessagingTestNames.Create();
        var connectionString = await postgres.CreateDatabaseAsync("publisher_messageid");
        await OutboxTestData.EnsureSchemaAsync(connectionString);
        var rowId = (await OutboxTestData.SeedAsync(connectionString, names, 1)).Single();

        // MarkProcessedAsync échoue au premier passage : la ligne est publiée, non marquée traitée, puis reprise au passage suivant.
        var markProcessedCalls = 0;
        var processor = OutboxProcessorInstance.Create(
            connectionString,
            names.ToConfiguration(rabbit.ConnectionString),
            new OutboxProcessorOptions { IntervalSeconds = 1 },
            storeHook: (method, _) =>
            {
                if (method.Name == "MarkProcessedAsync" && Interlocked.Increment(ref markProcessedCalls) == 1)
                    throw new InvalidOperationException("Simulated MarkProcessedAsync failure.");
                return Task.CompletedTask;
            });
        await using var client = await RabbitMqTestClient.ConnectAsync(rabbit.ConnectionString);
        try
        {
            await client.DeclareBoundQueueAsync(names.Exchange, names.Queue, names.RoutingKey);
            await processor.StartAsync();

            var first = await client.GetMessageAsync(names.Queue, Timeout);
            var second = await client.GetMessageAsync(names.Queue, Timeout);

            first.ShouldNotBeNull("the first publication should reach the queue");
            second.ShouldNotBeNull("the row should be published a second time after the failed MarkProcessedAsync");
            first.Properties.MessageId.ShouldBe(rowId.ToString(), "MessageId must be the outbox row Id (D1)");
            second.Properties.MessageId.ShouldBe(first.Properties.MessageId, "a republication must carry the same MessageId (defect 1.1)");
        }
        finally
        {
            await processor.DisposeAsync();
            await client.CleanupAsync(names.Exchange, names.Queue);
        }
    }

    /// <summary>
    /// Défaut 1.2 : le courtier refuse (nack) la publication, la ligne d'outbox ne doit donc pas être marquée traitée et
    /// <c>AttemptCount</c> doit valoir 1. Le nack est provoqué pour de vrai : la file liée a <c>x-max-length = 0</c>
    /// et <c>x-overflow = reject-publish</c>. <c>MaxPublishAttempts = 1</c> empêche le processeur de repasser sur la ligne.
    /// </summary>
    [Fact]
    public async Task Given_BrokerNack_When_Publishing_Then_OutboxRowStaysPending()
    {
        var names = MessagingTestNames.Create();
        var connectionString = await postgres.CreateDatabaseAsync("publisher_nack");
        await OutboxTestData.EnsureSchemaAsync(connectionString);
        var rowId = (await OutboxTestData.SeedAsync(connectionString, names, 1)).Single();

        var processor = OutboxProcessorInstance.Create(
            connectionString,
            names.ToConfiguration(rabbit.ConnectionString),
            new OutboxProcessorOptions { IntervalSeconds = 1, MaxPublishAttempts = 1 });
        await using var client = await RabbitMqTestClient.ConnectAsync(rabbit.ConnectionString);
        try
        {
            await client.DeclareBoundQueueAsync(names.Exchange, names.Queue, names.RoutingKey, RejectingQueueArguments);
            await processor.StartAsync();

            // Attend que le processeur ait statué sur la ligne : marquée traitée (défaut) ou échec comptabilisé (comportement attendu).
            await Eventually.AssertAsync(async () =>
            {
                await using var context = new TestMessagingDbContext(OutboxTestData.Options(connectionString));
                var row = await context.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == rowId);
                return row.ProcessedAtUtc is not null || row.AttemptCount >= 1;
            }, Timeout);

            await using var verification = new TestMessagingDbContext(OutboxTestData.Options(connectionString));
            var result = await verification.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == rowId);
            result.ProcessedAtUtc.ShouldBeNull("a message nacked by the broker must not be marked as processed (defect 1.2)");
            result.AttemptCount.ShouldBe(1);
        }
        finally
        {
            await processor.DisposeAsync();
            await client.CleanupAsync(names.Exchange, names.Queue);
        }
    }

    /// <summary>
    /// Garde du harnais (vert dès l'écriture) : prouve que la file à <c>x-max-length = 0</c> et <c>reject-publish</c> provoque bien un
    /// nack sur un canal à confirms. Sans lui, un test 1.2 rouge pourrait s'expliquer par le courtier et non par le producteur.
    /// </summary>
    [Fact]
    public async Task Given_RejectingQueue_When_PublishingOnConfirmChannel_Then_BrokerNacks()
    {
        var names = MessagingTestNames.Create();
        await using var client = await RabbitMqTestClient.ConnectAsync(rabbit.ConnectionString);
        var factory = new ConnectionFactory { Uri = new Uri(rabbit.ConnectionString) };
        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync(new CreateChannelOptions(
            publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true));
        try
        {
            await client.DeclareBoundQueueAsync(names.Exchange, names.Queue, names.RoutingKey, RejectingQueueArguments);

            await Should.ThrowAsync<PublishException>(async () =>
                await channel.BasicPublishAsync(names.Exchange, names.RoutingKey, mandatory: false,
                    basicProperties: new BasicProperties { Persistent = true }, body: "{}"u8.ToArray()));
        }
        finally
        {
            await client.CleanupAsync(names.Exchange, names.Queue);
        }
    }

    /// <summary>
    /// Défaut 1.7 (REV-01-011), moitié automatisable : une ligne d'outbox portant un <c>traceparent</c> connu est publiée sans aucun
    /// <c>ActivityListener</c> enregistré ; le message doit porter un en-tête <c>traceparent</c> du même <c>trace-id</c>.
    /// Le maillon HTTP (requête authentifiée vers l'outbox) reste couvert par CT-01-006.
    /// </summary>
    [Fact]
    public async Task Given_OutboxRowWithTraceParent_When_Published_Then_MessageCarriesSameTraceId()
    {
        const string traceId = "4bf92f3577b34da6a3ce929d0e0e4736";
        var names = MessagingTestNames.Create();
        var connectionString = await postgres.CreateDatabaseAsync("publisher_traceparent");
        await OutboxTestData.EnsureSchemaAsync(connectionString);
        await OutboxTestData.SeedAsync(connectionString, names, 1, traceParent: $"00-{traceId}-00f067aa0ba902b7-01");

        var processor = OutboxProcessorInstance.Create(
            connectionString,
            names.ToConfiguration(rabbit.ConnectionString),
            new OutboxProcessorOptions { IntervalSeconds = 1 });
        await using var client = await RabbitMqTestClient.ConnectAsync(rabbit.ConnectionString);
        try
        {
            await client.DeclareBoundQueueAsync(names.Exchange, names.Queue, names.RoutingKey);
            await processor.StartAsync();

            var message = await client.GetMessageAsync(names.Queue, Timeout);

            message.ShouldNotBeNull();
            message.Properties.Headers.ShouldNotBeNull("the published message must carry trace headers");
            message.Properties.Headers.TryGetValue("traceparent", out var header).ShouldBeTrue("a traceparent header is expected");
            var traceParent = header is byte[] bytes ? System.Text.Encoding.UTF8.GetString(bytes) : header?.ToString();
            traceParent.ShouldNotBeNull();
            traceParent.Split('-')[1].ShouldBe(traceId, "the message must continue the trace stored in the outbox row");
        }
        finally
        {
            await processor.DisposeAsync();
            await client.CleanupAsync(names.Exchange, names.Queue);
        }
    }

    private static Dictionary<string, object?> RejectingQueueArguments => new()
    {
        ["x-max-length"] = 0,
        ["x-overflow"] = "reject-publish"
    };
}
