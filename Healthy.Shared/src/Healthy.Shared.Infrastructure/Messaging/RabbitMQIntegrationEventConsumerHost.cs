using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Logging;
using Healthy.Shared.IntegrationEvents;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Hosted service that consumes integration events from RabbitMQ and dispatches them to registered handlers.
/// Supports dead-letter queues, delayed retries (one TTL queue per delay step, counter carried by the <c>x-retry-count</c> header)
/// and idempotency by MessageId.
/// </summary>
public sealed class RabbitMQIntegrationEventConsumerHost : IHostedService, IDisposable
{
    private const string DeadLetterExchangeName = "healthy.dlx";
    private const string RetryCountHeader = "x-retry-count";
    private const string LastErrorHeader = "x-last-error";
    private const int MaxLastErrorLength = 1000;
    private readonly ConnectionFactory _factory;
    private IConnection? _connection;
    private readonly IConfiguration _configuration;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<RabbitMQIntegrationEventConsumerHost> _logger;
    private readonly IntegrationEventConsumerOptions _options;
    private readonly IProcessedMessageStore _processedMessageStore;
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
        IProcessedMessageStore processedMessageStore)
    {
        _configuration = configuration;
        _serviceProvider = serviceProvider;
        _logger = logger;
        _options = options;
        _processedMessageStore = processedMessageStore;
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
                var channel = await _connection!.CreateChannelAsync(
                    new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
                    cancellationToken);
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

                // One retry queue per distinct delay (TTL fixed on the queue); expired messages return to the main queue via the default exchange.
                foreach (var delay in _options.RetryDelays.Distinct())
                {
                    await channel.QueueDeclareAsync(
                        queue: RetryQueueName(sub.QueueName, delay),
                        durable: true,
                        exclusive: false,
                        autoDelete: false,
                        arguments: new Dictionary<string, object?>
                        {
                            ["x-message-ttl"] = (int)delay.TotalMilliseconds,
                            ["x-dead-letter-exchange"] = string.Empty,
                            ["x-dead-letter-routing-key"] = sub.QueueName
                        },
                        cancellationToken: cancellationToken);
                }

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
        // Use a stable id so the claim (idempotency) survives redeliveries and retry copies. DeliveryTag changes each delivery, so never use it.
        var messageId = GetStableMessageId(sub.QueueName, ea);

        // Claim before processing so only one instance processes this message (avoids duplicate side effects e.g. two draft invoices).
        if (_options.UseIdempotency && !_processedMessageStore.TryClaim(messageId))
        {
            _logger.LogDebug("Message {" + LogPropertyNames.MessageId + "} already claimed or processed; acknowledging without reprocessing.", messageId);
            await channel.BasicAckAsync(ea.DeliveryTag, false);
            return;
        }

        // The retry counter travels with the message (header), not in memory: it survives restarts and works across instances.
        var retryCount = ReadRetryCount(ea.BasicProperties);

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
                object? evt;
                try
                {
                    var body = Encoding.UTF8.GetString(ea.Body.ToArray());
                    evt = JsonSerializer.Deserialize(body, sub.EventType, IntegrationEventJson.Options);
                }
                catch (JsonException ex)
                {
                    // An unreadable message does not heal with time: straight to the DLQ, no retry (D11).
                    _logger.LogError(ex, "Message {" + LogPropertyNames.MessageId + "} could not be deserialized as {" + LogPropertyNames.EventType + "}.",
                        messageId, sub.EventType.Name);
                    await DeadLetterAsync(sub, ea, channel, messageId, ex);
                    return;
                }

                if (evt is null)
                {
                    _logger.LogError("Deserialized message {" + LogPropertyNames.MessageId + "} was null for {" + LogPropertyNames.EventType + "}.",
                        messageId, sub.EventType.Name);
                    await DeadLetterAsync(sub, ea, channel, messageId, new InvalidOperationException("Deserialized message was null."));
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
                await channel.BasicAckAsync(ea.DeliveryTag, false);
            }
            finally
            {
                receiveActivity?.Dispose();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing integration event {" + LogPropertyNames.EventType + "} (" + LogPropertyNames.MessageId + "={MessageId}, Attempt={Attempt}).",
                sub.EventType.Name, messageId, retryCount + 1);
            // Release the claim first: the retry or DLQ copy keeps the same MessageId and must be processed when it comes back.
            if (_options.UseIdempotency)
                _processedMessageStore.RemoveClaim(messageId);

            if (retryCount < _options.MaxRetryCount)
            {
                var delay = _options.RetryDelays[Math.Min(retryCount, _options.RetryDelays.Count - 1)];
                _logger.LogWarning("Message {" + LogPropertyNames.MessageId + "} will be retried in {Delay} (retry {Retry}/{MaxRetry}).",
                    messageId, delay, retryCount + 1, _options.MaxRetryCount);
                await ForwardAsync(ea, channel, RetryQueueName(sub.QueueName, delay), retryCount + 1, ex);
            }
            else
            {
                _logger.LogWarning("Message {" + LogPropertyNames.MessageId + "} exceeded max retries ({MaxRetry}); moving it to the dead-letter queue.",
                    messageId, _options.MaxRetryCount);
                await DeadLetterAsync(sub, ea, channel, messageId, ex);
            }
        }
    }

    /// <summary>
    /// Sends the message to the dead-letter queue (or drops it with an error log when the DLQ is disabled). The claim is released first
    /// so a replay of the same MessageId is processed again (defect 1.3).
    /// </summary>
    private async Task DeadLetterAsync(SubscriptionRegistration sub, BasicDeliverEventArgs ea, IChannel channel, string messageId, Exception error)
    {
        if (_options.UseIdempotency)
            _processedMessageStore.RemoveClaim(messageId);

        if (!_options.UseDeadLetterQueue)
        {
            _logger.LogError(error, "Message {" + LogPropertyNames.MessageId + "} is dropped: no retry left and the dead-letter queue is disabled.", messageId);
            await channel.BasicAckAsync(ea.DeliveryTag, false);
            return;
        }

        await ForwardAsync(ea, channel, sub.QueueName + _options.DeadLetterQueueSuffix, ReadRetryCount(ea.BasicProperties), error);
    }

    /// <summary>
    /// Publishes a copy of the message (same body and properties, hence same MessageId and trace headers) to <paramref name="targetQueue"/>
    /// through the default exchange, waits for the broker confirmation, then acknowledges the original. If the copy cannot be confirmed,
    /// the original is rejected with requeue so that no message is lost (D11).
    /// </summary>
    private async Task ForwardAsync(BasicDeliverEventArgs ea, IChannel channel, string targetQueue, int retryCount, Exception error)
    {
        try
        {
            var properties = new BasicProperties(ea.BasicProperties);
            var headers = ea.BasicProperties.Headers is null
                ? new Dictionary<string, object?>()
                : new Dictionary<string, object?>(ea.BasicProperties.Headers);
            headers[RetryCountHeader] = retryCount;
            var message = error.Message;
            headers[LastErrorHeader] = message.Length > MaxLastErrorLength ? message[..MaxLastErrorLength] : message;
            properties.Headers = headers;

            await channel.BasicPublishAsync(
                exchange: string.Empty,
                routingKey: targetQueue,
                mandatory: false,
                basicProperties: properties,
                body: ea.Body);
            await channel.BasicAckAsync(ea.DeliveryTag, false);
        }
        catch (Exception publishError)
        {
            _logger.LogError(publishError, "Could not publish the copy to {Queue}; requeueing the original message.", targetQueue);
            await channel.BasicNackAsync(ea.DeliveryTag, false, requeue: true);
        }
    }

    /// <summary>Name of the retry queue of a delay step: <c>&lt;queue&gt;.retry.&lt;delay in ms&gt;ms</c>.</summary>
    private static string RetryQueueName(string queueName, TimeSpan delay) =>
        $"{queueName}.retry.{(long)delay.TotalMilliseconds}ms";

    /// <summary>Reads <c>x-retry-count</c> (0 when absent); accepts the numeric AMQP types and a textual byte[] value.</summary>
    private static int ReadRetryCount(IReadOnlyBasicProperties? properties)
    {
        if (properties?.Headers is null || !properties.Headers.TryGetValue(RetryCountHeader, out var value))
            return 0;
        return value switch
        {
            int i => i,
            long l => (int)Math.Min(l, int.MaxValue),
            short s => s,
            byte b => b,
            byte[] bytes when int.TryParse(Encoding.UTF8.GetString(bytes), out var parsed) => parsed,
            _ => 0
        };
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
