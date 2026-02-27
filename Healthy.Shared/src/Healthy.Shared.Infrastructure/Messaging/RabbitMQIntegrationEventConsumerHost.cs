using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using Healthy.Shared.Application.Common;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Hosted service that consumes integration events from RabbitMQ and dispatches them to registered handlers.
/// </summary>
public sealed class RabbitMQIntegrationEventConsumerHost : IHostedService, IDisposable
{
    private readonly IConnection _connection;
    private readonly IConfiguration _configuration;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<RabbitMQIntegrationEventConsumerHost> _logger;
    private readonly IntegrationEventConsumerOptions _options;
    private readonly string _exchangeName;
    private readonly ConcurrentBag<IModel> _channels = [];
    private readonly List<AsyncEventingBasicConsumer> _consumers = [];

    public RabbitMQIntegrationEventConsumerHost(
        IConfiguration configuration,
        IServiceProvider serviceProvider,
        ILogger<RabbitMQIntegrationEventConsumerHost> logger,
        IntegrationEventConsumerOptions options)
    {
        _configuration = configuration;
        _serviceProvider = serviceProvider;
        _logger = logger;
        _options = options;
        _exchangeName = configuration["RabbitMQ:ExchangeName"] ?? "healthy.exchange";

        var connectionString = configuration.GetConnectionString("RabbitMQ")
            ?? throw new InvalidOperationException("RabbitMQ connection string is not configured (ConnectionStrings:RabbitMQ).");
        var factory = new ConnectionFactory
        {
            Uri = new Uri(connectionString),
            DispatchConsumersAsync = true
        };
        _connection = factory.CreateConnection();
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (_options.Subscriptions.Count == 0)
        {
            _logger.LogInformation("No integration event subscriptions configured; consumer host is idle.");
            return Task.CompletedTask;
        }

        foreach (var sub in _options.Subscriptions)
        {
            try
            {
                var channel = _connection.CreateModel();
                _channels.Add(channel);

                channel.ExchangeDeclare(
                    exchange: _exchangeName,
                    type: ExchangeType.Topic,
                    durable: true,
                    autoDelete: false);

                channel.QueueDeclare(
                    queue: sub.QueueName,
                    durable: true,
                    exclusive: false,
                    autoDelete: false);
                channel.QueueBind(sub.QueueName, _exchangeName, sub.RoutingKey);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.Received += async (_, ea) => await OnMessageReceivedAsync(sub, ea, channel);
                channel.BasicConsume(queue: sub.QueueName, autoAck: false, consumer: consumer);
                _consumers.Add(consumer);

                _logger.LogInformation(
                    "Integration event consumer started: Queue={Queue}, RoutingKey={RoutingKey}, EventType={EventType}",
                    sub.QueueName, sub.RoutingKey, sub.EventType.Name);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to start consumer for queue {Queue}", sub.QueueName);
                throw;
            }
        }

        return Task.CompletedTask;
    }

    private async Task OnMessageReceivedAsync(SubscriptionRegistration sub, BasicDeliverEventArgs ea, IModel channel)
    {
        try
        {
            var body = Encoding.UTF8.GetString(ea.Body.ToArray());
            var evt = JsonSerializer.Deserialize(body, sub.EventType);
            if (evt is null)
            {
                _logger.LogWarning("Deserialized message was null for {EventType}; skipping.", sub.EventType.Name);
                channel.BasicAck(ea.DeliveryTag, false);
                return;
            }

            using var scope = _serviceProvider.CreateScope();
            var handlerType = typeof(IIntegrationEventHandler<>).MakeGenericType(sub.EventType);
            var handler = scope.ServiceProvider.GetService(handlerType);
            if (handler is null)
            {
                _logger.LogWarning("No handler registered for {EventType}; message acknowledged and skipped.", sub.EventType.Name);
                channel.BasicAck(ea.DeliveryTag, false);
                return;
            }

            var handleMethod = handlerType.GetMethod("HandleAsync", [sub.EventType, typeof(CancellationToken)]);
            if (handleMethod is null)
            {
                channel.BasicNack(ea.DeliveryTag, false, true);
                return;
            }

            var task = (Task?)handleMethod.Invoke(handler, [evt, CancellationToken.None]);
            if (task is not null)
                await task;

            channel.BasicAck(ea.DeliveryTag, false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing integration event {EventType}; nacking message.", sub.EventType.Name);
            channel.BasicNack(ea.DeliveryTag, false, true);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        foreach (var ch in _channels)
        {
            try { ch?.Close(); ch?.Dispose(); } catch { /* ignore */ }
        }
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        foreach (var ch in _channels)
            ch?.Dispose();
        _connection?.Dispose();
    }
}
