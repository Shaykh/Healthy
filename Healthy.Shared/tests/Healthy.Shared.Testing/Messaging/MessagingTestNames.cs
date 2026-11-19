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
    /// Limite connue : le DLX <c>healthy.dlx</c> est une constante du consumer host et reste partagé ;
    /// les DLQ restent isolées car dérivées du nom de file unique.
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
