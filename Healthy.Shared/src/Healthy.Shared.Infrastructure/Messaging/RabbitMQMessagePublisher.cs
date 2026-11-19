using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.Retry;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using RabbitMQ.Client.Events;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// RabbitMQ implementation of the message publisher.
/// Keeps a connection factory and recreates the connection when it drops (e.g. broker restart, network partition).
/// Also recreates the channel when closed (e.g. after client-side automatic recovery). Uses Polly retry for publish.
/// </summary>
public sealed class RabbitMQMessagePublisher : IMessagePublisher, IDisposable
{
    private readonly ConnectionFactory _factory;
    private readonly ILogger<RabbitMQMessagePublisher> _logger;
    private readonly string _exchangeName;
    private readonly ResiliencePipeline _publishPipeline;
    private readonly object _connectionLock = new();

    private IConnection? _connection;
    private IChannel? _channel;
    private bool _disposed;
    private readonly SemaphoreSlim _connectionSemaphore = new(1, 1);
    private readonly SemaphoreSlim _channelSemaphore = new(1, 1);

    public RabbitMQMessagePublisher(IConfiguration configuration, ILogger<RabbitMQMessagePublisher> logger)
    {
        _logger = logger;

        var connectionString = configuration.GetConnectionString("RabbitMQ")
            ?? throw new InvalidOperationException("RabbitMQ connection string is not configured.");

        _exchangeName = configuration["RabbitMQ:ExchangeName"] ?? "healthy.exchange";

        _factory = new ConnectionFactory
        {
            Uri = new Uri(connectionString),
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(10),
            RequestedHeartbeat = TimeSpan.FromSeconds(60)
        };

        EnsureConnectionAsync().GetAwaiter().GetResult();
        EnsureChannelAsync().GetAwaiter().GetResult();
        DeclareExchangeAsync().GetAwaiter().GetResult();

        _publishPipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                // Un nack du courtier (PublishException) n'est pas retenté ici : il remonte à l'outbox (MarkFailedAsync, AttemptCount).
                ShouldHandle = new PredicateBuilder().Handle<Exception>(ex => ex is not PublishException and not OperationCanceledException),
                MaxRetryAttempts = 3,
                Delay = TimeSpan.FromMilliseconds(500),
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                OnRetry = args =>
                {
                    _logger.LogWarning(args.Outcome.Exception, "Publish retry {Attempt}", args.AttemptNumber);
                    return ValueTask.CompletedTask;
                }
            })
            .Build();

        _logger.LogInformation("RabbitMQ connection established. Exchange: {ExchangeName}", _exchangeName);
    }

    private async Task EnsureConnectionAsync(CancellationToken cancellationToken = default)
    {
        await _connectionSemaphore.WaitAsync(cancellationToken);
        try
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(RabbitMQMessagePublisher));

            if (_connection is { IsOpen: true })
                return;

            TryDisposeChannel();
            await TryDisposeConnectionAsync();

            _connection = await _factory.CreateConnectionAsync(cancellationToken);
            _connection.ConnectionShutdownAsync += OnConnectionShutdownAsync;
        }
        finally
        {
            _connectionSemaphore.Release();
        }
    }

    private async Task OnConnectionShutdownAsync(object? sender, ShutdownEventArgs args)
    {
        if (args.Initiator == ShutdownInitiator.Application)
            return;
        await _connectionSemaphore.WaitAsync();
        try
        {
            if (_disposed)
                return;
            TryDisposeChannel();
        }
        finally
        {
            _connectionSemaphore.Release();
        }
    }

    private void TryDisposeChannel()
    {
        try
        {
            _channel?.Dispose();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Error disposing channel (may already be closed).");
        }
        _channel = null;
    }

    private async Task TryDisposeConnectionAsync()
    {
        try
        {
            if (_connection is { IsOpen: true })
                await _connection.CloseAsync();
            _connection?.Dispose();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Error disposing connection (may already be closed).");
        }
        _connection = null;
    }

    private async Task EnsureChannelAsync(CancellationToken cancellationToken = default)
    {
        await _channelSemaphore.WaitAsync(cancellationToken);
        try
        {
            if (_connection == null || !_connection.IsOpen)
                return;
            if (_channel is { IsOpen: true })
                return;
            TryDisposeChannel();
            try
            {
                _channel = await _connection.CreateChannelAsync(
                    new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
                    cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to create channel; connection may be closing.");
                throw;
            }
        }
        finally
        {
            _channelSemaphore.Release();
        }
    }

    private async Task DeclareExchangeAsync()
    {
        var channel = await GetChannelAsync();
        await DeclareExchangeAsync(channel);
    }

    private async Task DeclareExchangeAsync(IChannel channel, CancellationToken cancellationToken = default)
    {
        await channel.ExchangeDeclareAsync(
            exchange: _exchangeName,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);
    }

    private async Task<IChannel> GetChannelAsync(CancellationToken cancellationToken = default)
    {
        await EnsureConnectionAsync(cancellationToken);
        await EnsureChannelAsync(cancellationToken);
        return _channel!;
    }

    /// <inheritdoc />
    public Task PublishAsync<T>(T message, string exchange, string routingKey, CancellationToken cancellationToken = default) where T : class
    {
        var json = JsonSerializer.Serialize(message, IntegrationEventJson.Options);
        return PublishCoreAsync(Encoding.UTF8.GetBytes(json), exchange, routingKey, Guid.NewGuid().ToString(), cancellationToken);
    }

    /// <inheritdoc />
    public Task PublishJsonAsync(string payloadJson, string exchange, string routingKey, string? messageId = null, CancellationToken cancellationToken = default)
        => PublishCoreAsync(Encoding.UTF8.GetBytes(payloadJson), exchange, routingKey, messageId ?? Guid.NewGuid().ToString(), cancellationToken);

    /// <summary>
    /// Publie sur un canal à confirmations : <c>BasicPublishAsync</c> n'aboutit qu'une fois l'ack du courtier reçu et lève une
    /// <see cref="PublishException"/> sur nack. L'exception remonte à l'appelant (l'outbox appelle alors <c>MarkFailedAsync</c>).
    /// </summary>
    private async Task PublishCoreAsync(byte[] body, string exchange, string routingKey, string messageId, CancellationToken cancellationToken)
    {
        await _publishPipeline.ExecuteAsync(async ct =>
        {
            var channel = await GetChannelAsync(ct);
            if (channel.IsClosed)
            {
                _logger.LogWarning("Channel was closed; recreating.");
                TryDisposeChannel();
                await EnsureChannelAsync(ct);
                if (_channel != null)
                    await DeclareExchangeAsync(_channel, ct);
                channel = await GetChannelAsync(ct);
            }

            var properties = new BasicProperties
            {
                Persistent = true,
                MessageId = messageId,
                Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds()),
                ContentType = "application/json"
            };

            // La publication (et l'attente de la confirmation) s'exécute dans le span : sa durée est celle de l'envoi réel.
            using var activity = TraceContextPropagation.MessagingActivitySource.StartActivity("rabbitmq.publish", ActivityKind.Producer);
            if (activity != null)
            {
                activity.SetTag("messaging.system", "rabbitmq");
                activity.SetTag("messaging.destination", exchange);
                activity.SetTag("messaging.rabbitmq.routing_key", routingKey);
            }

            // Sans listener, l'activité est nulle : le contexte de Activity.Current (par ex. outbox.publish) est tout de même propagé.
            TraceContextPropagation.Inject(properties);

            await channel.BasicPublishAsync(
                exchange: exchange,
                routingKey: routingKey,
                basicProperties: properties,
                mandatory: false,
                body: body,
                cancellationToken: ct);

            _logger.LogDebug("Published message {MessageId} to {Exchange} / {RoutingKey}", messageId, exchange, routingKey);
        }, cancellationToken);
    }

    public void Dispose()
    {
        lock (_connectionLock)
        {
            if (_disposed)
                return;
            _disposed = true;
            TryDisposeChannel();
            TryDisposeConnectionAsync().GetAwaiter().GetResult();
        }
    }
}
