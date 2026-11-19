using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Healthy.Shared.Testing.Messaging;

/// <summary>
/// Client minimal de l'API HTTP de management RabbitMQ (<c>GET /api/queues/%2F/&lt;file&gt;</c>) pour les tests.
/// AMQP ne permet pas de lire le nombre de messages non acquittés ni le nombre d'acquittements d'une file ;
/// l'API de management les expose.
/// </summary>
public sealed class RabbitMqManagementClient : IDisposable
{
    private readonly HttpClient _http;

    /// <summary>Crée un client ; les identifiants sont extraits de la chaîne de connexion <c>amqp://</c>.</summary>
    /// <param name="managementUri">Adresse de l'API de management (voir <c>RabbitMqFixture.ManagementUri</c>).</param>
    /// <param name="amqpConnectionString">Chaîne de connexion <c>amqp://utilisateur:motdepasse@hôte:port</c>.</param>
    public RabbitMqManagementClient(Uri managementUri, string amqpConnectionString)
    {
        var credentials = Uri.UnescapeDataString(new Uri(amqpConnectionString).UserInfo);
        _http = new HttpClient { BaseAddress = managementUri };
        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(credentials)));
    }

    /// <summary>
    /// Lit les compteurs de la file. <c>Acknowledged</c> est le cumul des acquittements reçus par la file ; il vaut 0
    /// tant que l'échantillon de statistiques ne contient aucun acquittement (un échantillon périmé ne peut donc
    /// jamais faire croire qu'un acquittement a eu lieu).
    /// </summary>
    public async Task<QueueCounts> GetQueueCountsAsync(string queue, CancellationToken cancellationToken = default)
    {
        using var response = await _http.GetAsync($"/api/queues/%2F/{Uri.EscapeDataString(queue)}", cancellationToken);
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var root = document.RootElement;
        var acknowledged = root.TryGetProperty("message_stats", out var stats) && stats.TryGetProperty("ack", out var ack)
            ? ack.GetInt64()
            : 0;
        return new QueueCounts(
            root.TryGetProperty("messages_ready", out var ready) ? ready.GetInt64() : 0,
            root.TryGetProperty("messages_unacknowledged", out var unacked) ? unacked.GetInt64() : 0,
            acknowledged);
    }

    /// <summary>
    /// Attend qu'au moins <paramref name="expectedAcks"/> acquittements aient été enregistrés pour la file
    /// et que celle-ci n'ait plus de message prêt ni non acquitté. À appeler <b>avant</b> d'arrêter le consommateur.
    /// </summary>
    /// <exception cref="TimeoutException">Le signal n'est pas observé dans le délai imparti.</exception>
    public Task WaitForAcknowledgementAsync(string queue, TimeSpan timeout, long expectedAcks = 1) =>
        Eventually.AssertAsync(async () =>
        {
            var counts = await GetQueueCountsAsync(queue);
            return counts.Acknowledged >= expectedAcks && counts.Ready == 0 && counts.Unacknowledged == 0;
        }, timeout);

    /// <inheritdoc />
    public void Dispose() => _http.Dispose();
}

/// <summary>Compteurs d'une file lus par <see cref="RabbitMqManagementClient"/>.</summary>
/// <param name="Ready">Messages prêts (<c>messages_ready</c>).</param>
/// <param name="Unacknowledged">Messages délivrés et non acquittés (<c>messages_unacknowledged</c>).</param>
/// <param name="Acknowledged">Cumul des acquittements (<c>message_stats.ack</c>).</param>
public sealed record QueueCounts(long Ready, long Unacknowledged, long Acknowledged);
