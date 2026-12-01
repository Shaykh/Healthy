using Microsoft.Extensions.Configuration;

namespace Healthy.Shared.Testing.Messaging;

/// <summary>
/// Jeu de noms RabbitMQ uniques pour un test. Le courtier est partagé par la collection :
/// sans noms uniques, un message publié par un test pourrait être routé vers la file d'un autre.
/// </summary>
/// <param name="Exchange">Exchange topic unique (<c>test.exchange.&lt;suffixe&gt;</c>).</param>
/// <param name="Queue">File unique (<c>test.queue.&lt;suffixe&gt;</c>) ; sa DLQ dérivée est donc isolée aussi.</param>
/// <param name="RoutingKey">Clé de routage unique (<c>test.&lt;suffixe&gt;</c>).</param>
public sealed record MessagingTestNames(string Exchange, string Queue, string RoutingKey)
{
    /// <summary>Nom de la file de rebut dérivée (<c>&lt;file&gt;.dlq</c>), créée par l'hôte consommateur.</summary>
    public string DeadLetterQueue => $"{Queue}.dlq";

    /// <summary>Nom de la file de retry d'un palier (<c>&lt;file&gt;.retry.&lt;délai en ms&gt;ms</c>, D4 de l'itération 01), créée par l'hôte consommateur.</summary>
    /// <param name="delayMilliseconds">Délai du palier, en millisecondes.</param>
    public string RetryQueue(int delayMilliseconds) => $"{Queue}.retry.{delayMilliseconds}ms";

    /// <summary>Crée un jeu de noms uniques (suffixe aléatoire).</summary>
    public static MessagingTestNames Create()
    {
        var suffix = Guid.NewGuid().ToString("N")[..12];
        return new MessagingTestNames($"test.exchange.{suffix}", $"test.queue.{suffix}", $"test.{suffix}");
    }

    /// <summary>
    /// Produit une configuration en mémoire utilisable telle quelle par <c>RabbitMQMessagePublisher</c>
    /// et <c>RabbitMQIntegrationEventConsumerHost</c> : <c>ConnectionStrings:RabbitMQ</c> et <c>RabbitMQ:ExchangeName</c>.
    /// </summary>
    /// <param name="rabbitConnectionString">Chaîne de connexion <c>amqp://</c> du courtier de test.</param>
    /// <param name="postgresConnectionString">Chaîne PostgreSQL optionnelle, exposée sous <c>ConnectionStrings:DefaultConnection</c>.</param>
    /// <remarks>
    /// Limites connues :
    /// <list type="bullet">
    /// <item>le DLX <c>healthy.dlx</c> est une constante de l'hôte consommateur et reste partagé ; les DLQ restent isolées car dérivées du nom de file unique ;</item>
    /// <item>cette isolation ne vaut que pour les flux dont le test maîtrise l'exchange (producteur, hôte consommateur, lignes d'outbox écrites par le test).
    /// Les handlers d'événements de domaine des services écrivent le littéral <c>healthy.exchange</c> dans l'outbox
    /// (<c>RabbitMQ:ExchangeName</c> n'agit que sur la déclaration et la liaison) : un flux traversant un vrai handler producteur
    /// n'est donc <b>pas</b> isolé tant que le défaut 1.9 du plan de travail n'est pas corrigé (itération 01).</item>
    /// </list>
    /// </remarks>
    public IConfiguration ToConfiguration(string rabbitConnectionString, string? postgresConnectionString = null)
    {
        var values = new Dictionary<string, string?>
        {
            ["ConnectionStrings:RabbitMQ"] = rabbitConnectionString,
            ["RabbitMQ:ExchangeName"] = Exchange
        };
        if (postgresConnectionString is not null)
            values["ConnectionStrings:DefaultConnection"] = postgresConnectionString;

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }
}
