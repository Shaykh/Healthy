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
using RabbitMQ.Client.Exceptions;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Service hébergé qui consomme les événements d'intégration RabbitMQ et les distribue aux handlers enregistrés.
/// Gère les files mortes (DLQ), les retries différés (une file à TTL par palier de délai, compteur porté par l'en-tête <c>x-retry-count</c>)
/// et l'idempotence par <c>MessageId</c>.
/// </summary>
public sealed class RabbitMQIntegrationEventConsumerHost : IHostedService, IDisposable
{
    private const string DeadLetterExchangeName = "healthy.dlx";
    private const string RetryCountHeader = "x-retry-count";
    private const string LastErrorHeader = "x-last-error";
    private const int MaxLastErrorLength = 1000;

    /// <summary>
    /// Attente avant de remettre en file un original dont la copie n'a pu être confirmée même après redéclaration (REV-01-015) ; 1 s.
    /// Modifiable par les seuls tests (interne), pour prouver l'interruption de l'attente sans dépendre de la charge de la machine.
    /// </summary>
    internal TimeSpan RequeueDelayOnCopyFailure { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>Attente avant la première tentative de recréation du canal d'un consommateur (D18).</summary>
    private static readonly TimeSpan RecoveryInitialDelay = TimeSpan.FromSeconds(1);

    /// <summary>Plafond de l'attente croissante entre deux tentatives de recréation (D18).</summary>
    private static readonly TimeSpan RecoveryMaxDelay = TimeSpan.FromSeconds(30);

    /// <summary>Durée maximale de la tentative de connexion faite pendant <see cref="StartAsync"/> ; au-delà, la connexion se poursuit en arrière-plan (D23).</summary>
    private static readonly TimeSpan StartupAttemptTimeout = TimeSpan.FromSeconds(5);

    private readonly ConnectionFactory _factory;
    private IConnection? _connection;
    private readonly IConfiguration _configuration;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<RabbitMQIntegrationEventConsumerHost> _logger;
    private readonly IntegrationEventConsumerOptions _options;
    private readonly IProcessedMessageStore _processedMessageStore;
    private readonly string _exchangeName;
    /// <summary>Canal courant de chaque abonnement, par nom de file ; remplacé quand le consommateur est recréé (7.7).</summary>
    private readonly ConcurrentDictionary<string, IChannel> _channels = new();
    /// <summary>Abonnements dont la reprise est en cours (un seul <see cref="RecoverSubscriptionAsync"/> par file).</summary>
    private readonly ConcurrentDictionary<string, Task> _recoveries = new();
    /// <summary>Annulé en tête de <see cref="StopAsync"/> : interrompt l'attente avant requeue et distingue un arrêt normal d'un canal fermé (REV-01-024).</summary>
    private readonly CancellationTokenSource _stopping = new();
    /// <summary>Tâche de connexion en arrière-plan (D23), non nulle seulement si le courtier était injoignable au démarrage.</summary>
    private Task? _startup;
    private Dictionary<Type, IIntegrationEventInvoker> _invokers = [];
    private Dictionary<Type, Type> _handlerTypes = [];

    /// <summary>Canaux actuellement associés aux abonnements (un par abonnement) ; interne pour les tests de reprise.</summary>
    internal IReadOnlyCollection<IChannel> ConsumerChannels => _channels.Values.ToArray();

    /// <summary>Initialise l'hôte de consommation ; la connexion au courtier n'est établie qu'au démarrage (<see cref="StartAsync"/>).</summary>
    /// <exception cref="InvalidOperationException">Levée lorsque <c>ConnectionStrings:RabbitMQ</c> n'est pas configurée ou que les options sont invalides.</exception>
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
        _options = ValidateOptions(options);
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

    /// <summary>
    /// Valide les options au démarrage : si des retries sont permis, les délais doivent exister et être strictement positifs
    /// (sinon le <c>catch</c> du traitement lèverait lui-même une exception et le message resterait non acquitté).
    /// </summary>
    private static IntegrationEventConsumerOptions ValidateOptions(IntegrationEventConsumerOptions options)
    {
        if (options.MaxRetryCount > 0 && (options.RetryDelays.Count == 0 || options.RetryDelays.Any(d => d <= TimeSpan.Zero)))
            throw new InvalidOperationException("IntegrationEventConsumerOptions.RetryDelays must contain at least one delay and every delay must be positive when MaxRetryCount is greater than zero.");
        return options;
    }

    private async Task EnsureConnectionAsync(CancellationToken cancellationToken)
    {
        if (_connection != null)
            return;
        _connection = await _factory.CreateConnectionAsync(cancellationToken);
        _logger.LogInformation("Connected to RabbitMQ.");
    }

    /// <summary>
    /// Démarre l'hôte. Si le courtier est injoignable, le démarrage de l'application n'échoue pas et n'est pas bloqué (D23) : après une
    /// première tentative bornée à <see cref="StartupAttemptTimeout"/>, la connexion puis les abonnements sont établis en arrière-plan
    /// avec l'attente croissante bornée de la reprise (<see cref="NextRecoveryDelay"/>), jusqu'au succès ou à l'arrêt (<see cref="StopAsync"/>).
    /// Une fois connecté, la reprise par canal (D18) et la récupération automatique de connexion du client s'appliquent comme avant.
    /// </summary>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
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

        try
        {
            using var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _stopping.Token);
            attempt.CancelAfter(StartupAttemptTimeout);
            await ConnectAndSubscribeAsync(attempt.Token);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested || _stopping.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "RabbitMQ is unavailable at startup; connecting and subscribing in the background (next attempt in {Delay}).", RecoveryInitialDelay);
            _startup = Task.Run(ConnectInBackgroundAsync);
        }
    }

    /// <summary>Établit la connexion si besoin, puis démarre les abonnements qui n'ont pas encore de canal (reprise possible après un échec partiel).</summary>
    private async Task ConnectAndSubscribeAsync(CancellationToken cancellationToken)
    {
        await EnsureConnectionAsync(cancellationToken);
        foreach (var sub in _options.Subscriptions)
        {
            if (!_channels.ContainsKey(sub.QueueName))
                await StartSubscriptionAsync(sub, cancellationToken);
        }
    }

    /// <summary>
    /// Connexion et abonnements en arrière-plan quand le courtier était injoignable au démarrage (D23) : même attente croissante bornée
    /// que <see cref="RecoverSubscriptionAsync"/> (<see cref="NextRecoveryDelay"/>), jusqu'au succès ou à l'arrêt de l'hôte.
    /// </summary>
    private async Task ConnectInBackgroundAsync()
    {
        var delay = RecoveryInitialDelay;
        while (!_stopping.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(delay, _stopping.Token);
                await ConnectAndSubscribeAsync(_stopping.Token);
                _logger.LogInformation("Integration event consumers started in the background after RabbitMQ became available.");
                return;
            }
            catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                delay = NextRecoveryDelay(delay);
                _logger.LogWarning(ex, "Could not connect to RabbitMQ and start the consumers; next attempt in {Delay}.", delay);
            }
        }
    }

    /// <summary>
    /// Crée le canal d'un abonnement, déclare sa topologie (exchange, file, DLQ, files de retry) et démarre son consommateur
    /// (acquittement manuel). Utilisé au démarrage et par la reprise après fermeture du canal (7.7, D18) ; la topologie étant
    /// déclarée de façon idempotente, la recréation est sans effet de bord.
    /// </summary>
    private async Task StartSubscriptionAsync(SubscriptionRegistration sub, CancellationToken cancellationToken)
    {
        IChannel? channel = null;
        try
        {
            channel = await _connection!.CreateChannelAsync(
                new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
                cancellationToken);

            await channel.ExchangeDeclareAsync(
                exchange: _exchangeName,
                type: ExchangeType.Topic,
                durable: true,
                autoDelete: false,
                cancellationToken: cancellationToken);

            if (_options.UseDeadLetterQueue)
                await DeclareDeadLetterQueueAsync(channel, sub, cancellationToken);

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

            // Une file de retry par délai distinct (TTL fixé sur la file) ; les messages expirés retournent dans la file principale via l'exchange par défaut.
            foreach (var delay in _options.RetryDelays.Distinct())
                await DeclareRetryQueueAsync(channel, sub, delay, cancellationToken);

            var current = channel;
            var consumer = new AsyncEventingBasicConsumer(channel);
            consumer.ReceivedAsync += async (_, ea) => await OnMessageReceivedAsync(sub, ea, current);
            _channels[sub.QueueName] = channel;
            channel.ChannelShutdownAsync += (_, args) => OnChannelShutdownAsync(sub, current, args);
            await channel.BasicConsumeAsync(
                queue: sub.QueueName,
                autoAck: false,
                consumer: consumer,
                cancellationToken: cancellationToken);

            _logger.LogInformation(
                "Integration event consumer started: Queue={Queue}, RoutingKey={RoutingKey}, " + LogPropertyNames.EventType + "={" + LogPropertyNames.EventType + "}, DLQ={UseDlq}",
                sub.QueueName, sub.RoutingKey, sub.EventType.Name, _options.UseDeadLetterQueue);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start consumer for queue {Queue}", sub.QueueName);
            if (channel is not null)
            {
                _channels.TryRemove(new KeyValuePair<string, IChannel>(sub.QueueName, channel));
                TryDisposeChannel(channel);
            }
            throw;
        }
    }

    /// <summary>
    /// Fermeture du canal d'un consommateur (par le courtier, par une erreur de protocole ou par l'application) : l'hôte recrée le canal
    /// et le consommateur dans le processus (7.7, D18), sans arrêter l'application. Ne fait rien si l'hôte s'arrête, si le canal a déjà
    /// été remplacé, ou si la connexion est coupée (la récupération automatique du client recrée alors les canaux et les consommateurs ;
    /// les recréer ici les dupliquerait).
    /// </summary>
    private Task OnChannelShutdownAsync(SubscriptionRegistration sub, IChannel channel, ShutdownEventArgs args)
    {
        if (_stopping.IsCancellationRequested)
            return Task.CompletedTask;
        if (!_channels.TryGetValue(sub.QueueName, out var current) || !ReferenceEquals(current, channel))
            return Task.CompletedTask;
        if (_connection is not { IsOpen: true })
        {
            _logger.LogInformation("Channel of queue {Queue} closed because the connection is down; the client automatic recovery restores it.", sub.QueueName);
            return Task.CompletedTask;
        }

        _logger.LogWarning(
            "Channel of the consumer of queue {Queue} was closed (initiator {Initiator}, code {ReplyCode}, {ReplyText}); recreating the channel and the consumer.",
            sub.QueueName, args.Initiator, args.ReplyCode, args.ReplyText);
        // Une seule reprise par file ; elle s'exécute hors du thread de l'événement de fermeture.
        _recoveries.GetOrAdd(sub.QueueName, _ => Task.Run(() => RecoverSubscriptionAsync(sub, channel)));
        return Task.CompletedTask;
    }

    /// <summary>
    /// Recrée le canal et le consommateur d'un abonnement, avec une attente croissante bornée entre les tentatives
    /// (<see cref="NextRecoveryDelay"/>), jusqu'au succès ou à l'arrêt de l'hôte. Les messages non acquittés du canal fermé sont remis
    /// en file par le courtier ; l'idempotence par <c>MessageId</c> absorbe les redélivrances.
    /// </summary>
    private async Task RecoverSubscriptionAsync(SubscriptionRegistration sub, IChannel closedChannel)
    {
        var delay = RecoveryInitialDelay;
        try
        {
            while (!_stopping.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(delay, _stopping.Token);
                    TryDisposeChannel(closedChannel);
                    _channels.TryRemove(new KeyValuePair<string, IChannel>(sub.QueueName, closedChannel));
                    if (_connection is not { IsOpen: true })
                        throw new InvalidOperationException("The RabbitMQ connection is not open.");
                    await StartSubscriptionAsync(sub, _stopping.Token);
                    _logger.LogInformation("Consumer of queue {Queue} recreated after the channel was closed.", sub.QueueName);
                    return;
                }
                catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    delay = NextRecoveryDelay(delay);
                    _logger.LogWarning(ex, "Could not recreate the consumer of queue {Queue}; next attempt in {Delay}.", sub.QueueName, delay);
                }
            }
        }
        finally
        {
            _recoveries.TryRemove(sub.QueueName, out _);
        }
    }

    /// <summary>Attente avant la tentative suivante : doublement, plafonné à <see cref="RecoveryMaxDelay"/> (1 s, 2 s, 4 s, ... 30 s). Interne pour être testable.</summary>
    internal static TimeSpan NextRecoveryDelay(TimeSpan current) =>
        TimeSpan.FromTicks(Math.Min(current.Ticks * 2, RecoveryMaxDelay.Ticks));

    private void TryDisposeChannel(IChannel channel)
    {
        try
        {
            channel.Dispose();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Error disposing a consumer channel (may already be closed).");
        }
    }

    /// <summary>
    /// Déclare l'exchange de file morte, la DLQ <c>&lt;file&gt;.dlq</c> et sa liaison. Idempotent : utilisé au démarrage et pour recréer
    /// une DLQ supprimée (REV-01-015).
    /// </summary>
    private async Task DeclareDeadLetterQueueAsync(IChannel channel, SubscriptionRegistration sub, CancellationToken cancellationToken)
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

    /// <summary>
    /// Déclare la file de retry d'un palier de délai (TTL fixé sur la file ; à l'expiration, le message revient dans la file principale
    /// par l'exchange par défaut). Idempotent : utilisé au démarrage et pour recréer une file supprimée (REV-01-015).
    /// </summary>
    private static Task DeclareRetryQueueAsync(IChannel channel, SubscriptionRegistration sub, TimeSpan delay, CancellationToken cancellationToken) =>
        channel.QueueDeclareAsync(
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

    /// <summary>
    /// Traite une livraison : claim d'idempotence, handler, puis acquittement, retry différé ou DLQ. Interne pour être testable.
    /// Seul un message « déjà traité » est acquitté sans traitement (REV-02-001) ; un message « en cours » est rendu au courtier
    /// (<see cref="DeferInProgressAsync"/>) et une indisponibilité du magasin d'idempotence entraîne un rejet avec requeue après un délai borné.
    /// </summary>
    internal async Task OnMessageReceivedAsync(SubscriptionRegistration sub, BasicDeliverEventArgs ea, IChannel channel)
    {
        // Use a stable id so the claim (idempotency) survives redeliveries and retry copies. DeliveryTag changes each delivery, so never use it.
        var messageId = GetStableMessageId(sub.QueueName, ea);

        // Claim before processing so only one instance processes this message (avoids duplicate side effects e.g. two draft invoices).
        if (_options.UseIdempotency)
        {
            ClaimResult claim;
            try
            {
                claim = await _processedMessageStore.TryClaimAsync(messageId);
            }
            catch (Exception ex)
            {
                // Store indisponible : sans claim, on ne sait pas si le message a été traité. Ni acquittement ni traitement : rejet avec requeue
                // après un délai borné, le message revient quand le store répond de nouveau (REV-02-001).
                _logger.LogError(ex, "Could not claim message {" + LogPropertyNames.MessageId + "} (idempotency store unavailable); requeueing it after {Delay}.",
                    messageId, RequeueDelayOnCopyFailure);
                await NackWithRequeueAfterDelayAsync(ea, channel, "the idempotency store is unavailable");
                return;
            }

            if (claim == ClaimResult.AlreadyProcessed)
            {
                _logger.LogDebug("Message {" + LogPropertyNames.MessageId + "} already processed; acknowledging without reprocessing.", messageId);
                await channel.BasicAckAsync(ea.DeliveryTag, false);
                return;
            }

            if (claim == ClaimResult.InProgress)
            {
                await DeferInProgressAsync(sub, ea, channel, messageId);
                return;
            }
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

                // Le gestionnaire a réussi : les étapes suivantes n'entrent plus dans la logique d'échec du gestionnaire (REV-01-009).
                await CompleteAfterSuccessAsync(ea, channel, messageId);
            }
            finally
            {
                receiveActivity?.Dispose();
            }
        }
        catch (PermanentIntegrationEventException ex)
        {
            // Échec définitif (D5) : le payload ne guérira pas, DLQ directe sans retry. DeadLetterAsync libère le claim puis acquitte l'original.
            _logger.LogError(ex, "Permanent failure processing integration event {" + LogPropertyNames.EventType + "} (" + LogPropertyNames.MessageId + "={MessageId}); moving it straight to the dead-letter queue without retry.",
                sub.EventType.Name, messageId);
            await DeadLetterAsync(sub, ea, channel, messageId, ex);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing integration event {" + LogPropertyNames.EventType + "} (" + LogPropertyNames.MessageId + "={MessageId}, Attempt={Attempt}).",
                sub.EventType.Name, messageId, retryCount + 1);
            // Release the claim first: the retry or DLQ copy keeps the same MessageId and must be processed when it comes back.
            await ReleaseClaimAsync(messageId);

            if (retryCount < _options.MaxRetryCount)
            {
                var delay = _options.RetryDelays[Math.Min(retryCount, _options.RetryDelays.Count - 1)];
                _logger.LogWarning("Message {" + LogPropertyNames.MessageId + "} will be retried in {Delay} (retry {Retry}/{MaxRetry}).",
                    messageId, delay, retryCount + 1, _options.MaxRetryCount);
                await ForwardAsync(ea, channel, RetryQueueName(sub.QueueName, delay), retryCount + 1, ex,
                    () => DeclareRetryQueueAsync(channel, sub, delay, CancellationToken.None));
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
    /// Étapes qui suivent un handler réussi : marquage « traité » puis acquittement. Un échec de l'une ou l'autre est journalisé
    /// mais ne supprime <b>pas</b> le claim et ne déclenche aucun retry : le handler a réussi et ne doit pas être rappelé.
    /// Si l'acquittement échoue, la redélivrance éventuelle est dédupliquée par le claim, toujours présent.
    /// </summary>
    private async Task CompleteAfterSuccessAsync(BasicDeliverEventArgs ea, IChannel channel, string messageId)
    {
        try
        {
            await _processedMessageStore.MarkProcessedAsync(messageId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Handler succeeded but marking message {" + LogPropertyNames.MessageId + "} as processed failed; the claim is kept and no retry is scheduled.", messageId);
        }

        try
        {
            await channel.BasicAckAsync(ea.DeliveryTag, false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Handler succeeded but acknowledging message {" + LogPropertyNames.MessageId + "} failed; a redelivery will be deduplicated by the claim.", messageId);
        }
    }

    /// <summary>
    /// Libère le claim du message. Une exception du magasin d'idempotence (base indisponible) est journalisée et <b>n'est pas propagée</b> (REV-02-001) :
    /// le retry ou la DLQ doit quand même avoir lieu, sinon le message resterait non acquitté sur le canal. Le claim non libéré expire
    /// seul (D4) et le message est alors repris : il n'est jamais acquitté sans traitement tant qu'il n'est pas « traité ».
    /// </summary>
    private async Task ReleaseClaimAsync(string messageId)
    {
        if (!_options.UseIdempotency)
            return;
        try
        {
            await _processedMessageStore.RemoveClaimAsync(messageId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not release the claim of message {" + LogPropertyNames.MessageId + "}; it expires on its own and the message is retried or dead-lettered anyway.", messageId);
        }
    }

    /// <summary>
    /// Message « en cours » (REV-02-001) : une autre instance le traite, ou une tentative précédente a été interrompue avant la fin
    /// (crash) et son claim n'a pas encore expiré. Le message n'est <b>pas</b> acquitté : une copie est publiée dans la file de retry du
    /// premier palier, <b>sans incrémenter</b> <c>x-retry-count</c> (le budget de tentatives n'est pas consommé, aucune boucle chaude).
    /// Il revient après le délai et est traité si le claim a expiré entre-temps. Sans palier configuré, rejet avec requeue après un délai borné.
    /// </summary>
    private async Task DeferInProgressAsync(SubscriptionRegistration sub, BasicDeliverEventArgs ea, IChannel channel, string messageId)
    {
        if (_options.RetryDelays.Count == 0)
        {
            _logger.LogInformation("Message {" + LogPropertyNames.MessageId + "} is being processed (claim in progress) and no retry tier is configured; requeueing it after {Delay}.",
                messageId, RequeueDelayOnCopyFailure);
            await NackWithRequeueAfterDelayAsync(ea, channel, "the message is being processed");
            return;
        }

        var delay = _options.RetryDelays[0];
        _logger.LogInformation("Message {" + LogPropertyNames.MessageId + "} is being processed (claim in progress); it is not acknowledged and comes back in {Delay} without using a retry attempt.",
            messageId, delay);
        await ForwardAsync(ea, channel, RetryQueueName(sub.QueueName, delay), ReadRetryCount(ea.BasicProperties),
            new InvalidOperationException("The message is being processed by another consumer, or a previous attempt has not expired yet (claim in progress)."),
            () => DeclareRetryQueueAsync(channel, sub, delay, CancellationToken.None));
    }

    /// <summary>
    /// Envoie le message en file morte (ou l'abandonne avec un log d'erreur si la DLQ est désactivée). Le claim est libéré d'abord,
    /// afin qu'un rejeu du même MessageId soit retraité (défaut 1.3).
    /// </summary>
    private async Task DeadLetterAsync(SubscriptionRegistration sub, BasicDeliverEventArgs ea, IChannel channel, string messageId, Exception error)
    {
        await ReleaseClaimAsync(messageId);

        if (!_options.UseDeadLetterQueue)
        {
            _logger.LogError(error, "Message {" + LogPropertyNames.MessageId + "} is dropped: no retry left and the dead-letter queue is disabled.", messageId);
            await channel.BasicAckAsync(ea.DeliveryTag, false);
            return;
        }

        await ForwardAsync(ea, channel, sub.QueueName + _options.DeadLetterQueueSuffix, ReadRetryCount(ea.BasicProperties), error,
            () => DeclareDeadLetterQueueAsync(channel, sub, CancellationToken.None));
    }

    /// <summary>
    /// Publie une copie du message (même corps et mêmes propriétés, donc mêmes MessageId et en-têtes de trace) vers <paramref name="targetQueue"/>
    /// par l'exchange par défaut, attend la confirmation du courtier, puis acquitte l'original. La copie est publiée avec <c>mandatory: true</c> :
    /// si la file cible n'existe pas, le courtier renvoie le message (basic.return) et une <see cref="PublishReturnException"/> est levée.
    /// L'hôte redéclare alors la file cible (<paramref name="redeclareTarget"/>, idempotent) et retente la copie <b>une seule fois</b>
    /// (REV-01-015). Si la copie reste non confirmée (redéclaration impossible, nack, canal fermé), l'original n'est jamais acquitté :
    /// après une attente bornée de <see cref="RequeueDelayOnCopyFailure"/>, il est rejeté avec requeue, ce qui borne la fréquence de
    /// redélivrance au lieu de le faire boucler (D11, REV-01-002, REV-01-015). Si le canal est fermé (par exemple par le courtier lors de
    /// la redéclaration), le rejet échoue : l'échec est journalisé en <c>Critical</c> et n'est pas propagé. Aucun message n'est perdu, le
    /// courtier remet en file tout message non acquitté à la fermeture du canal, et l'hôte recrée le canal et le consommateur de cette
    /// file dans le processus (7.7, D18 ; limite de REV-01-019 levée par l'itération 06).
    /// Si l'hôte s'arrête pendant l'attente (<see cref="StopAsync"/>), l'attente est interrompue et l'échec du rejet est journalisé en <c>Information</c> (REV-01-024).
    /// </summary>
    internal async Task ForwardAsync(
        BasicDeliverEventArgs ea, IChannel channel, string targetQueue, int retryCount, Exception error, Func<Task> redeclareTarget)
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

            try
            {
                await PublishCopyAsync(channel, targetQueue, properties, ea.Body);
            }
            catch (PublishReturnException)
            {
                _logger.LogWarning("Target queue {Queue} does not exist (copy returned by the broker); redeclaring it and retrying the copy once.", targetQueue);
                await redeclareTarget();
                await PublishCopyAsync(channel, targetQueue, properties, ea.Body);
            }

            await channel.BasicAckAsync(ea.DeliveryTag, false);
        }
        catch (Exception publishError)
        {
            _logger.LogCritical(publishError,
                "Could not publish the copy to {Queue}; requeueing the original message after {Delay}.", targetQueue, RequeueDelayOnCopyFailure);
            await NackWithRequeueAfterDelayAsync(ea, channel, $"a failed copy to {targetQueue}");
        }
    }

    /// <summary>
    /// Attend <see cref="RequeueDelayOnCopyFailure"/> (interrompue par <see cref="StopAsync"/>) puis rejette l'original avec requeue.
    /// Un échec du rejet (canal fermé) est journalisé et n'est pas propagé (REV-01-019, REV-01-024) ; <paramref name="reason"/> complète le journal.
    /// </summary>
    private async Task NackWithRequeueAfterDelayAsync(BasicDeliverEventArgs ea, IChannel channel, string reason)
    {
        try
        {
            await Task.Delay(RequeueDelayOnCopyFailure, _stopping.Token);
        }
        catch (OperationCanceledException)
        {
            // Host stopping: skip the remaining wait, the nack below is still attempted.
        }

        try
        {
            await channel.BasicNackAsync(ea.DeliveryTag, false, requeue: true);
        }
        catch (Exception nackError) when (_stopping.IsCancellationRequested)
        {
            _logger.LogInformation(nackError,
                "Could not nack the original message after {Reason}; the host is stopping. The broker requeues the message.",
                reason);
        }
        catch (Exception nackError)
        {
            // Le canal est fermé (par exemple par le courtier pendant la redéclaration de la file cible) : le courtier remet en file
            // tout message non acquitté à la fermeture du canal, rien n'est donc perdu ; l'hôte recrée le canal et le consommateur (7.7, D18).
            _logger.LogCritical(nackError,
                "Could not nack the original message after {Reason}; the channel is closed. The broker requeues the message and the host recreates the consumer of this subscription.",
                reason);
        }
    }

    private static ValueTask PublishCopyAsync(IChannel channel, string targetQueue, BasicProperties properties, ReadOnlyMemory<byte> body) =>
        channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: targetQueue,
            mandatory: true,
            basicProperties: properties,
            body: body);

    /// <summary>Nom de la file de retry d'un palier de délai : <c>&lt;file&gt;.retry.&lt;délai en ms&gt;ms</c>.</summary>
    private static string RetryQueueName(string queueName, TimeSpan delay) =>
        $"{queueName}.retry.{(long)delay.TotalMilliseconds}ms";

    /// <summary>
    /// Lit <c>x-retry-count</c> (0 si absent) ; accepte les types numériques AMQP et une valeur texte <c>byte[]</c>.
    /// Toute valeur négative est ramenée à 0 (REV-01-008). Interne pour être testable.
    /// </summary>
    internal static int ReadRetryCount(IReadOnlyBasicProperties? properties)
    {
        if (properties?.Headers is null || !properties.Headers.TryGetValue(RetryCountHeader, out var value))
            return 0;
        var count = value switch
        {
            int i => i,
            long l => (int)Math.Clamp(l, int.MinValue, int.MaxValue),
            short s => s,
            byte b => b,
            byte[] bytes when int.TryParse(Encoding.UTF8.GetString(bytes), out var parsed) => parsed,
            _ => 0
        };
        return Math.Max(0, count);
    }

    /// <summary>
    /// Renvoie un identifiant stable d'une redélivrance à l'autre, pour que le compteur de retry et la DLQ fonctionnent correctement.
    /// Utilise le MessageId s'il est présent ; sinon un hachage du corps, de sorte qu'un même contenu obtienne la même clé.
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

    /// <summary>Arrête l'hôte : signale l'arrêt, attend les reprises et la connexion en cours (dans la limite de <paramref name="cancellationToken"/>), puis ferme les canaux.</summary>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _stopping.CancelAsync();
        // La connexion en arrière-plan et les reprises en cours observent l'annulation ; on les attend (bornées par le jeton d'arrêt de l'hôte).
        try
        {
            var pending = _recoveries.Values.ToList();
            if (_startup is not null)
                pending.Add(_startup);
            await Task.WhenAll(pending).WaitAsync(cancellationToken);
        }
        catch { /* ignore */ }
        foreach (var ch in _channels.Values)
        {
            try
            {
                await ch.CloseAsync(cancellationToken);
                ch.Dispose();
            }
            catch { /* ignore */ }
        }
    }

    /// <summary>Libère les canaux, la connexion et le jeton d'arrêt.</summary>
    public void Dispose()
    {
        foreach (var ch in _channels.Values)
            ch?.Dispose();
        _connection?.Dispose();
        _stopping.Dispose();
    }
}
