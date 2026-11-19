using System.Text;
using RabbitMQ.Client;

namespace Healthy.Shared.Testing.Messaging;

/// <summary>
/// Client RabbitMQ minimal pour les tests : publie des messages bruts et inspecte les files,
/// indépendamment du code de production testé.
/// </summary>
public sealed class RabbitMqTestClient : IAsyncDisposable
{
    private readonly IConnection _connection;
    private readonly IChannel _channel;

    private RabbitMqTestClient(IConnection connection, IChannel channel)
    {
        _connection = connection;
        _channel = channel;
    }

    /// <summary>Ouvre une connexion et un canal vers le courtier de test.</summary>
    /// <param name="connectionString">Chaîne de connexion <c>amqp://</c>.</param>
    public static async Task<RabbitMqTestClient> ConnectAsync(string connectionString)
    {
        var factory = new ConnectionFactory { Uri = new Uri(connectionString) };
        var connection = await factory.CreateConnectionAsync();
        var channel = await connection.CreateChannelAsync();
        return new RabbitMqTestClient(connection, channel);
    }

    /// <summary>
    /// Déclare l'exchange topic (durable, mêmes paramètres que le code de production) et une file liée par la clé de routage.
    /// </summary>
    /// <param name="exchange">Exchange topic à déclarer.</param>
    /// <param name="queue">File à déclarer et à lier.</param>
    /// <param name="routingKey">Clé de routage de la liaison.</param>
    /// <param name="queueArguments">Arguments optionnels de la file (par exemple <c>x-max-length</c> et <c>x-overflow</c> pour provoquer un nack).</param>
    public async Task DeclareBoundQueueAsync(string exchange, string queue, string routingKey,
        IDictionary<string, object?>? queueArguments = null)
    {
        await _channel.ExchangeDeclareAsync(exchange, ExchangeType.Topic, durable: true, autoDelete: false);
        await _channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false, arguments: queueArguments);
        await _channel.QueueBindAsync(queue, exchange, routingKey);
    }

    /// <summary>
    /// Déclare une file durable sans la lier à un exchange, avec des arguments optionnels. Sert à reproduire des files créées par une
    /// version précédente du code (arguments historiques) avant le démarrage de l'hôte testé.
    /// </summary>
    /// <param name="queue">File à déclarer.</param>
    /// <param name="queueArguments">Arguments optionnels de la file.</param>
    public Task DeclareQueueAsync(string queue, IDictionary<string, object?>? queueArguments = null) =>
        _channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false, arguments: queueArguments);

    /// <summary>Publie un corps texte brut ; le <c>MessageId</c> AMQP est posé s'il est fourni.</summary>
    public async Task PublishRawAsync(string exchange, string routingKey, string body, string? messageId = null)
    {
        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json",
            MessageId = messageId
        };
        await _channel.BasicPublishAsync(exchange, routingKey, mandatory: false, basicProperties: properties,
            body: Encoding.UTF8.GetBytes(body));
    }

    /// <summary>
    /// Lit un message par <c>BasicGet</c> (acquittement automatique), en réessayant jusqu'à expiration du délai.
    /// Renvoie <c>null</c> si aucun message n'arrive à temps.
    /// </summary>
    public async Task<ReceivedMessage?> GetMessageAsync(string queue, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        do
        {
            var result = await _channel.BasicGetAsync(queue, autoAck: true);
            if (result is not null)
                return new ReceivedMessage(Encoding.UTF8.GetString(result.Body.ToArray()), result.BasicProperties, result.RoutingKey);
            await Task.Delay(100);
        } while (DateTime.UtcNow < deadline);

        return null;
    }

    /// <summary>Nombre de messages prêts (non encore délivrés) dans la file.</summary>
    public async Task<uint> GetQueueDepthAsync(string queue)
    {
        var declared = await _channel.QueueDeclarePassiveAsync(queue);
        return declared.MessageCount;
    }

    /// <summary>
    /// Supprime la file (sans effet si elle n'existe pas). À appeler en fin de test, y compris pour la file de rebut <c>&lt;file&gt;.dlq</c>.
    /// </summary>
    public Task DeleteQueueAsync(string queue) => _channel.QueueDeleteAsync(queue, ifUnused: false, ifEmpty: false);

    /// <summary>Supprime l'exchange (sans effet s'il n'existe pas). À appeler en fin de test.</summary>
    public Task DeleteExchangeAsync(string exchange) => _channel.ExchangeDeleteAsync(exchange, ifUnused: false);

    /// <summary>
    /// Nettoyage de fin de test qui ne masque jamais l'échec d'origine : ouvre un canal dédié (le canal principal peut avoir été
    /// fermé par une erreur AMQP, par exemple une file absente) et avale toute erreur de suppression au lieu de la propager.
    /// À appeler dans un <c>finally</c>.
    /// </summary>
    /// <param name="exchange">Exchange à supprimer.</param>
    /// <param name="queues">Files à supprimer (y compris la file de rebut <c>&lt;file&gt;.dlq</c>).</param>
    public async Task CleanupAsync(string exchange, params string[] queues)
    {
        try
        {
            await using var channel = await _connection.CreateChannelAsync();
            foreach (var queue in queues)
                await channel.QueueDeleteAsync(queue, ifUnused: false, ifEmpty: false);
            await channel.ExchangeDeleteAsync(exchange, ifUnused: false);
        }
        catch (Exception exception)
        {
            // Les erreurs de nettoyage sont volontairement ignorées : les noms sont uniques et le conteneur est éphémère.
            Console.Error.WriteLine($"RabbitMQ test cleanup failed and was ignored: {exception.Message}");
        }
    }

    /// <summary>Vide la file et renvoie le nombre de messages supprimés.</summary>
    public Task<uint> PurgeAsync(string queue) => _channel.QueuePurgeAsync(queue);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _channel.DisposeAsync();
        await _connection.DisposeAsync();
    }
}

/// <summary>Message lu par <see cref="RabbitMqTestClient.GetMessageAsync"/>.</summary>
/// <param name="Body">Corps décodé en UTF-8.</param>
/// <param name="Properties">Propriétés AMQP (<c>MessageId</c>, en-têtes, etc.).</param>
/// <param name="RoutingKey">Clé de routage de livraison.</param>
public sealed record ReceivedMessage(string Body, IReadOnlyBasicProperties Properties, string RoutingKey);
