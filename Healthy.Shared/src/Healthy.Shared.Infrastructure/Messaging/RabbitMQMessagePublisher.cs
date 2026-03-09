using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Healthy.Shared.Application.Common;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.Retry;
using RabbitMQ.Client;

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
    private IModel? _channel;
    private bool _disposed;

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

        EnsureConnection();
        EnsureChannel();
        DeclareExchange();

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

    private void EnsureConnection()
    {
        lock (_connectionLock)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(RabbitMQMessagePublisher));

            if (_connection is { IsOpen: true })
                return;

            TryDisposeChannel();
            TryDisposeConnection();

            _connection = _factory.CreateConnection();
            _connection.ConnectionShutdown += OnConnectionShutdown;
        }
    }

    private void OnConnectionShutdown(object? sender, ShutdownEventArgs args)
    {
        if (args.Initiator == ShutdownInitiator.Application)
            return;
        lock (_connectionLock)
        {
            if (_disposed)
                return;
            TryDisposeChannel();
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

    private void TryDisposeConnection()
    {
        try
        {
            _connection?.Close();
            _connection?.Dispose();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Error disposing connection (may already be closed).");
        }
        _connection = null;
    }

    private void EnsureChannel()
    {
        lock (_connectionLock)
        {
            if (_connection == null || !_connection.IsOpen)
                return;
            if (_channel is { IsOpen: true })
                return;
            TryDisposeChannel();
            try
            {
                _channel = _connection.CreateModel();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to create channel; connection may be closing.");
                throw;
            }
        }
    }

    private void DeclareExchange()
    {
        var channel = GetChannel();
        DeclareExchange(channel);
    }

    private void DeclareExchange(IModel channel)
    {
        channel.ExchangeDeclare(
            exchange: _exchangeName,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false);
    }

    private IModel GetChannel()
    {
        EnsureConnection();
        EnsureChannel();
        lock (_connectionLock)
        {
            if (_channel == null || !_channel.IsOpen)
            {
                EnsureChannel();
            }
            if (_channel == null)
                throw new InvalidOperationException("RabbitMQ channel is not available. The connection may be closed.");
            return _channel;
        }
    }

    public async Task PublishAsync<T>(T message, string exchange, string routingKey, CancellationToken cancellationToken = default) where T : class
    {
        await _publishPipeline.ExecuteAsync(async ct =>
        {
            var channel = GetChannel();
            if (channel.IsClosed)
            {
                _logger.LogWarning("Channel was closed; recreating.");
                lock (_connectionLock)
                {
                    TryDisposeChannel();
                    EnsureChannel();
                    if (_channel != null)
                        DeclareExchange(_channel);
                }
                channel = GetChannel();
            }

            var json = JsonSerializer.Serialize(message);
            var body = Encoding.UTF8.GetBytes(json);

            var properties = channel.CreateBasicProperties();
            properties.Persistent = true;
            properties.MessageId = Guid.NewGuid().ToString();
            properties.Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            properties.ContentType = "application/json";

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

            channel.BasicPublish(exchange: exchange, routingKey: routingKey, basicProperties: properties, body: body);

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
            var channel = GetChannel();
            if (channel.IsClosed)
            {
                _logger.LogWarning("Channel was closed; recreating.");
                lock (_connectionLock)
                {
                    TryDisposeChannel();
                    EnsureChannel();
                    if (_channel != null)
                        DeclareExchange(_channel);
                }
                channel = GetChannel();
            }

            var body = Encoding.UTF8.GetBytes(payloadJson);
            var properties = channel.CreateBasicProperties();
            properties.Persistent = true;
            properties.MessageId = Guid.NewGuid().ToString();
            properties.Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            properties.ContentType = "application/json";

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

            channel.BasicPublish(exchange: exchange, routingKey: routingKey, basicProperties: properties, body: body);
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
            TryDisposeConnection();
        }
    }
}
