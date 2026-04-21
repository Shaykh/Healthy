using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Logging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Hosted service that consumes integration events from RabbitMQ and dispatches them to registered handlers.
/// Supports dead-letter queues, max retry count, and idempotency by MessageId.
/// </summary>
public sealed class RabbitMQIntegrationEventConsumerHost : IHostedService, IDisposable
{
    private const string DeadLetterExchangeName = "healthy.dlx";
    private readonly ConnectionFactory _factory;
    private IConnection? _connection;
    private readonly IConfiguration _configuration;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<RabbitMQIntegrationEventConsumerHost> _logger;
    private readonly IntegrationEventConsumerOptions _options;
    private readonly IProcessedMessageStore _processedMessageStore;
    private readonly IMessageRetryStore _retryStore;
    private readonly string _exchangeName;
    private readonly ConcurrentBag<IChannel> _channels = [];
    private readonly List<AsyncEventingBasicConsumer> _consumers = [];
    private Dictionary<Type, IIntegrationEventInvoker> _invokers = [];
    private Dictionary<Type, Type> _handlerTypes = [];

    public RabbitMQIntegrationEventConsumerHost(
        IConfiguration configuration,
        IServiceProvider serviceProvider,
        ILogger<RabbitMQIntegrationEventConsumerHost> logger,
        IntegrationEventConsumerOptions options,
        IProcessedMessageStore processedMessageStore,
        IMessageRetryStore retryStore)
    {
        _configuration = configuration;
        _serviceProvider = serviceProvider;
        _logger = logger;
        _options = options;
        _processedMessageStore = processedMessageStore;
        _retryStore = retryStore;
        _exchangeName = configuration["RabbitMQ:ExchangeName"] ?? "healthy.exchange";

        var connectionString = configuration.GetConnectionString("RabbitMQ")
            ?? throw new InvalidOperationException("RabbitMQ connection string is not configured (ConnectionStrings:RabbitMQ).");

        _factory = new ConnectionFactory
        {
            Uri = new Uri(connectionString),
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(10)
        };
    }

    private async Task EnsureConnectionAsync()
    {
        if (_connection != null)
            return;
        _connection = await _factory.CreateConnectionAsync();
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await EnsureConnectionAsync();
        if (_options.Subscriptions.Count == 0)
        {
            _logger.LogInformation("No integration event subscriptions configured; consumer host is idle.");
        }

        // Build typed invokers and handler types once per event type (no reflection on hot path).
        var invokers = new Dictionary<Type, IIntegrationEventInvoker>(_options.Subscriptions.Count);
        var handlerTypes = new Dictionary<Type, Type>(_options.Subscriptions.Count);
        foreach (var sub in _options.Subscriptions)
        {
            var invokerType = typeof(IntegrationEventInvoker<>).MakeGenericType(sub.EventType);
            invokers[sub.EventType] = (IIntegrationEventInvoker)Activator.CreateInstance(invokerType)!;
            handlerTypes[sub.EventType] = typeof(IIntegrationEventHandler<>).MakeGenericType(sub.EventType);
        }
        _invokers = invokers;
        _handlerTypes = handlerTypes;

        foreach (var sub in _options.Subscriptions)
        {
            try
            {
                var channel = await _connection!.CreateChannelAsync();
                _channels.Add(channel);

                await channel.ExchangeDeclareAsync(
                    exchange: _exchangeName,
                    type: ExchangeType.Topic,
                    durable: true,
                    autoDelete: false,
                    cancellationToken: cancellationToken);

                if (_options.UseDeadLetterQueue)
                {
                    await channel.ExchangeDeclareAsync(
                        exchange: DeadLetterExchangeName,
                        type: ExchangeType.Direct,
                        durable: true,
                        autoDelete: false,
                        cancellationToken: cancellationToken);

                    var dlqName = sub.QueueName + _options.DeadLetterQueueSuffix;
                    await channel.QueueDeclareAsync(
                        queue: dlqName,
                        durable: true,
                        exclusive: false,
                        autoDelete: false,
                        cancellationToken: cancellationToken);
                    await channel.QueueBindAsync(dlqName, DeadLetterExchangeName, dlqName, cancellationToken: cancellationToken);
                }

                var queueArguments = new Dictionary<string, object?>();
                if (_options.UseDeadLetterQueue)
                {
                    queueArguments["x-dead-letter-exchange"] = DeadLetterExchangeName;
                    queueArguments["x-dead-letter-routing-key"] = sub.QueueName + _options.DeadLetterQueueSuffix;
                }

                await channel.QueueDeclareAsync(
                    queue: sub.QueueName,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    arguments: queueArguments.Count > 0 ? queueArguments : null,
                    cancellationToken: cancellationToken);
                await channel.QueueBindAsync(sub.QueueName, _exchangeName, sub.RoutingKey, cancellationToken: cancellationToken);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, ea) => await OnMessageReceivedAsync(sub, ea, channel);
                await channel.BasicConsumeAsync(
                    queue: sub.QueueName,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: cancellationToken);
                _consumers.Add(consumer);

                _logger.LogInformation(
                    "Integration event consumer started: Queue={Queue}, RoutingKey={RoutingKey}, " + LogPropertyNames.EventType + "={" + LogPropertyNames.EventType + "}, DLQ={UseDlq}",
                    sub.QueueName, sub.RoutingKey, sub.EventType.Name, _options.UseDeadLetterQueue);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to start consumer for queue {Queue}", sub.QueueName);
                throw;
            }
        }
    }

    private async Task OnMessageReceivedAsync(SubscriptionRegistration sub, BasicDeliverEventArgs ea, IChannel channel)
    {
        // Use a stable id so retry count and DLQ work across redeliveries. DeliveryTag changes each delivery, so never use it for retry key.
        var messageId = GetStableMessageId(sub.QueueName, ea);

        // Claim before processing so only one instance processes this message (avoids duplicate side effects e.g. two draft invoices).
        if (_options.UseIdempotency && !_processedMessageStore.TryClaim(messageId))
        {
            _logger.LogDebug("Message {" + LogPropertyNames.MessageId + "} already claimed or processed; acknowledging without reprocessing.", messageId);
            await channel.BasicAckAsync(ea.DeliveryTag, false);
            return;
        }

        var attemptCount = _retryStore.GetAttemptCount(messageId);
        if (attemptCount >= _options.MaxRetryCount)
        {
            _logger.LogWarning(
                "Message {" + LogPropertyNames.MessageId + "} exceeded max retries ({MaxRetry}); nacking without requeue → message goes to DLQ.",
                messageId, _options.MaxRetryCount);
            _retryStore.Remove(messageId);
            await channel.BasicNackAsync(ea.DeliveryTag, false, requeue: false);
            return;
        }

        try
        {
            Activity? receiveActivity = TraceContextPropagation.TryExtract(ea.BasicProperties, out var parentContext)
                ? TraceContextPropagation.MessagingActivitySource.StartActivity("rabbitmq.consume", ActivityKind.Consumer, parentContext)
                : TraceContextPropagation.MessagingActivitySource.StartActivity("rabbitmq.consume", ActivityKind.Consumer);
            if (receiveActivity != null)
            {
                receiveActivity.SetTag("messaging.system", "rabbitmq");
                receiveActivity.SetTag("messaging.destination", sub.QueueName);
                receiveActivity.SetTag("messaging.rabbitmq.routing_key", sub.RoutingKey);
            }

            try
            {
                var body = Encoding.UTF8.GetString(ea.Body.ToArray());
                var evt = JsonSerializer.Deserialize(body, sub.EventType);
                if (evt is null)
                {
                    _logger.LogWarning("Deserialized message was null for {" + LogPropertyNames.EventType + "}; skipping.", sub.EventType.Name);
                    await channel.BasicAckAsync(ea.DeliveryTag, false);
                    return;
                }

                using var scope = _serviceProvider.CreateScope();
                var handlerType = _handlerTypes[sub.EventType];
                if (scope.ServiceProvider.GetService(handlerType) is null)
                {
                    _logger.LogWarning("No handler registered for {EventType}; message acknowledged and skipped.", sub.EventType.Name);
                    await channel.BasicAckAsync(ea.DeliveryTag, false);
                    return;
                }

                var invoker = _invokers[sub.EventType];
                await invoker.InvokeAsync(scope.ServiceProvider, evt, CancellationToken.None);

                _processedMessageStore.MarkProcessed(messageId);
                _retryStore.Remove(messageId);
                await channel.BasicAckAsync(ea.DeliveryTag, false);
            }
            finally
            {
                receiveActivity?.Dispose();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing integration event {" + LogPropertyNames.EventType + "} (" + LogPropertyNames.MessageId + "={MessageId}, Attempt={Attempt}); nacking message.",
                sub.EventType.Name, messageId, attemptCount + 1);
            if (_options.UseIdempotency)
                _processedMessageStore.RemoveClaim(messageId);
            _retryStore.IncrementAttempt(messageId);
            await channel.BasicNackAsync(ea.DeliveryTag, false, requeue: true);
        }
    }

    /// <summary>
    /// Returns an identifier that is stable across redeliveries so retry count and DLQ work correctly.
    /// Uses MessageId when present; otherwise a hash of the body so the same message content gets the same key.
    /// </summary>
    private static string GetStableMessageId(string queueName, BasicDeliverEventArgs ea)
    {
        var id = ea.BasicProperties?.MessageId?.Trim();
        if (!string.IsNullOrEmpty(id))
            return id;
        var body = ea.Body.ToArray();
        if (body.Length == 0)
            return $"empty-{queueName}-{ea.DeliveryTag}";
        var hash = SHA256.HashData(body);
        var hex = Convert.ToHexString(hash)[..Math.Min(24, hash.Length * 2)];
        return $"body-{queueName}-{hex}";
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        foreach (var ch in _channels)
        {
            try
            {
                await ch.CloseAsync(cancellationToken);
                ch.Dispose();
            }
            catch { /* ignore */ }
        }
    }

    public void Dispose()
    {
        foreach (var ch in _channels)
            ch?.Dispose();
        _connection?.Dispose();
    }
}
