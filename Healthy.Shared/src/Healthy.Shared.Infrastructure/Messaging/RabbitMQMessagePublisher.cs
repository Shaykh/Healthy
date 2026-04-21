using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Healthy.Shared.Application.Common;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.Retry;
using RabbitMQ.Client;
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

    private async Task EnsureConnectionAsync()
    {
        await _connectionSemaphore.WaitAsync();
        try
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(RabbitMQMessagePublisher));

            if (_connection is { IsOpen: true })
                return;

            TryDisposeChannel();
            await TryDisposeConnectionAsync();

            _connection = await _factory.CreateConnectionAsync();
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

    private async Task EnsureChannelAsync()
    {
        await _channelSemaphore.WaitAsync();
        try
        {
            if (_connection == null || !_connection.IsOpen)
                return;
            if (_channel is { IsOpen: true })
                return;
            TryDisposeChannel();
            try
            {
                _channel = await _connection.CreateChannelAsync();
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

    private async Task DeclareExchangeAsync(IChannel channel)
    {
        await channel.ExchangeDeclareAsync(
            exchange: _exchangeName,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false);
    }

    private async Task<IChannel> GetChannelAsync()
    {
        await EnsureConnectionAsync();
        await EnsureChannelAsync();
        return _channel!;
    }

    public async Task PublishAsync<T>(T message, string exchange, string routingKey, CancellationToken cancellationToken = default) where T : class
    {
        await _publishPipeline.ExecuteAsync(async ct =>
        {
            var channel = await GetChannelAsync();
            if (channel.IsClosed)
            {
                _logger.LogWarning("Channel was closed; recreating.");
                TryDisposeChannel();
                await EnsureChannelAsync();
                if (_channel != null)
                    await DeclareExchangeAsync(_channel);
                channel = await GetChannelAsync();
            }

            var json = JsonSerializer.Serialize(message);
            ReadOnlyMemory<byte> body = Encoding.UTF8.GetBytes(json);

            var properties = new BasicProperties
            {
                Persistent = true,
                MessageId = Guid.NewGuid().ToString(),
                Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds()),
                ContentType = "application/json"
            };

            using (var activity = TraceContextPropagation.MessagingActivitySource.StartActivity("rabbitmq.publish", ActivityKind.Producer))
            {
                if (activity != null)
                {
                    activity.SetTag("messaging.system", "rabbitmq");
                    activity.SetTag("messaging.destination", exchange);
                    activity.SetTag("messaging.rabbitmq.routing_key", routingKey);
                    TraceContextPropagation.Inject(properties);
                }
            }

            await channel.BasicPublishAsync(
                exchange: exchange,
                routingKey: routingKey,
                basicProperties: properties,
                mandatory: false,
                body: body,
                cancellationToken: cancellationToken);

            _logger.LogInformation(
                "Message published to exchange: {Exchange}, routing key: {RoutingKey}, message type: {MessageType}",
                exchange, routingKey, typeof(T).Name);

            await Task.CompletedTask;
        }, cancellationToken);
    }

    public async Task PublishJsonAsync(string payloadJson, string exchange, string routingKey, CancellationToken cancellationToken = default)
    {
        await _publishPipeline.ExecuteAsync(async ct =>
        {
            var channel = await GetChannelAsync();
            if (channel.IsClosed)
            {
                _logger.LogWarning("Channel was closed; recreating.");
                TryDisposeChannel();
                await EnsureChannelAsync();
                if (_channel != null)
                    await DeclareExchangeAsync(_channel);
                channel = await GetChannelAsync();
            }

            var body = Encoding.UTF8.GetBytes(payloadJson);
            var properties = new BasicProperties
            {
                Persistent = true,
                MessageId = Guid.NewGuid().ToString(),
                Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds()),
                ContentType = "application/json"
            };

            using (var activity = TraceContextPropagation.MessagingActivitySource.StartActivity("rabbitmq.publish", ActivityKind.Producer))
            {
                if (activity != null)
                {
                    activity.SetTag("messaging.system", "rabbitmq");
                    activity.SetTag("messaging.destination", exchange);
                    activity.SetTag("messaging.rabbitmq.routing_key", routingKey);
                    TraceContextPropagation.Inject(properties);
                }
            }

            await channel.BasicPublishAsync(
                exchange: exchange,
                routingKey: routingKey,
                basicProperties: properties,
                mandatory: false,
                body: body,
                cancellationToken: cancellationToken);
            _logger.LogDebug("Published JSON payload to {Exchange} / {RoutingKey}", exchange, routingKey);
            await Task.CompletedTask;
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
