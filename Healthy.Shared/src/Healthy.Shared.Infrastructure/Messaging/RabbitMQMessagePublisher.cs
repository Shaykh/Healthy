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
/// Uses automatic connection recovery and recreates the channel when closed (e.g. after recovery).
/// </summary>
public sealed class RabbitMQMessagePublisher : IMessagePublisher, IDisposable
{
    private readonly IConnection _connection;
    private readonly ILogger<RabbitMQMessagePublisher> _logger;
    private readonly string _exchangeName;
    private readonly ResiliencePipeline _publishPipeline;
    private IModel? _channel;
    private readonly object _channelLock = new();

    public RabbitMQMessagePublisher(IConfiguration configuration, ILogger<RabbitMQMessagePublisher> logger)
    {
        _logger = logger;

        var connectionString = configuration.GetConnectionString("RabbitMQ")
            ?? throw new InvalidOperationException("RabbitMQ connection string is not configured.");

        _exchangeName = configuration["RabbitMQ:ExchangeName"] ?? "healthy.exchange";

        var factory = new ConnectionFactory
        {
            Uri = new Uri(connectionString),
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(10),
            RequestedHeartbeat = TimeSpan.FromSeconds(60)
        };

        _connection = factory.CreateConnection();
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

    private void EnsureChannel()
    {
        lock (_channelLock)
        {
            if (_channel is { IsOpen: true })
                return;
            _channel?.Dispose();
            _channel = _connection.CreateModel();
        }
    }

    private void DeclareExchange()
    {
        var channel = GetChannel();
        channel.ExchangeDeclare(
            exchange: _exchangeName,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false);
    }

    private IModel GetChannel()
    {
        EnsureChannel();
        lock (_channelLock)
        {
            return _channel!;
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
                lock (_channelLock)
                {
                    _channel?.Dispose();
                    _channel = _connection.CreateModel();
                    DeclareExchange();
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

            channel.BasicPublish(exchange: exchange, routingKey: routingKey, basicProperties: properties, body: body);

            _logger.LogInformation(
                "Message published to exchange: {Exchange}, routing key: {RoutingKey}, message type: {MessageType}",
                exchange, routingKey, typeof(T).Name);

            await Task.CompletedTask;
        }, cancellationToken);
    }


    public void Dispose()
    {
        lock (_channelLock)
        {
            _channel?.Close();
            _channel?.Dispose();
            _channel = null;
        }
        _connection?.Close();
        _connection?.Dispose();
    }
}
