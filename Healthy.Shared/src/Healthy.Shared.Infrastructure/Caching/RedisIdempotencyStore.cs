using System.Text.Json;
using System.Text.Json.Serialization;
using StackExchange.Redis;

namespace Healthy.Shared.Infrastructure.Caching;

/// <summary>
/// Magasin d'idempotence sur Redis (D8). La réservation est atomique : <c>SET key value NX PX ttl</c>. La fin et la libération ne s'appliquent
/// que si la valeur porte encore le jeton de l'appelant (script Lua exécuté de façon atomique côté serveur).
/// </summary>
public sealed class RedisIdempotencyStore : IIdempotencyStore
{
    private const int MaxReserveAttempts = 3;

    // KEYS[1] = clé ; ARGV[1] = jeton ; ARGV[2] = nouvelle valeur ; ARGV[3] = durée en millisecondes.
    private const string CompleteScript = """
        local current = redis.call('get', KEYS[1])
        if not current then return 0 end
        local entry = cjson.decode(current)
        if entry['t'] == ARGV[1] and entry['s'] == 'r' then
            redis.call('set', KEYS[1], ARGV[2], 'PX', ARGV[3])
            return 1
        end
        return 0
        """;

    // KEYS[1] = clé ; ARGV[1] = jeton.
    private const string ReleaseScript = """
        local current = redis.call('get', KEYS[1])
        if not current then return 0 end
        local entry = cjson.decode(current)
        if entry['t'] == ARGV[1] and entry['s'] == 'r' then
            return redis.call('del', KEYS[1])
        end
        return 0
        """;

    private readonly IConnectionMultiplexer _connection;

    /// <summary>Crée le magasin sur une connexion Redis partagée.</summary>
    public RedisIdempotencyStore(IConnectionMultiplexer connection) => _connection = connection;

    /// <inheritdoc />
    public async Task<IdempotencyReservation> TryReserveAsync(string key, string fingerprint, TimeSpan reservationTtl, CancellationToken cancellationToken = default)
    {
        var database = _connection.GetDatabase();
        var token = Guid.NewGuid().ToString("N");
        var reserved = JsonSerializer.Serialize(new Entry { State = "r", Fingerprint = fingerprint, Token = token });

        // Si la clé expire entre le SET refusé et la lecture, on retente la réservation.
        for (var attempt = 0; attempt < MaxReserveAttempts; attempt++)
        {
            if (await database.StringSetAsync(key, reserved, reservationTtl, When.NotExists))
                return new IdempotencyReservation(IdempotencyOutcome.Reserved, token);

            var existing = await database.StringGetAsync(key);
            if (existing.IsNull)
                continue;

            var entry = JsonSerializer.Deserialize<Entry>((string)existing!)!;
            if (!string.Equals(entry.Fingerprint, fingerprint, StringComparison.Ordinal))
                return new IdempotencyReservation(IdempotencyOutcome.FingerprintMismatch);

            return entry.State == "c" && entry.Response is not null
                ? new IdempotencyReservation(IdempotencyOutcome.Completed, Response: entry.Response.ToResponse())
                : new IdempotencyReservation(IdempotencyOutcome.InProgress);
        }

        return new IdempotencyReservation(IdempotencyOutcome.InProgress);
    }

    /// <inheritdoc />
    public async Task CompleteAsync(string key, string token, IdempotentResponse response, TimeSpan retention, CancellationToken cancellationToken = default)
    {
        var current = await _connection.GetDatabase().StringGetAsync(key);
        if (current.IsNull)
            return;

        var entry = JsonSerializer.Deserialize<Entry>((string)current!)!;
        var completed = JsonSerializer.Serialize(new Entry
        {
            State = "c",
            Fingerprint = entry.Fingerprint,
            Token = token,
            Response = StoredResponse.From(response)
        });
        await _connection.GetDatabase().ScriptEvaluateAsync(
            CompleteScript,
            [(RedisKey)key],
            [token, completed, (long)retention.TotalMilliseconds]);
    }

    /// <inheritdoc />
    public async Task ReleaseAsync(string key, string token, CancellationToken cancellationToken = default) =>
        await _connection.GetDatabase().ScriptEvaluateAsync(ReleaseScript, [(RedisKey)key], [token]);

    // Noms de propriétés courts : le script Lua lit « s » (état) et « t » (jeton) avec cjson.
    private sealed class Entry
    {
        [JsonPropertyName("s")]
        public string State { get; set; } = "r";

        [JsonPropertyName("f")]
        public string Fingerprint { get; set; } = string.Empty;

        [JsonPropertyName("t")]
        public string Token { get; set; } = string.Empty;

        [JsonPropertyName("r")]
        public StoredResponse? Response { get; set; }
    }

    private sealed class StoredResponse
    {
        public int Status { get; set; }

        public Dictionary<string, string> Headers { get; set; } = [];

        public byte[] Body { get; set; } = [];

        public static StoredResponse From(IdempotentResponse response) =>
            new() { Status = response.StatusCode, Headers = new Dictionary<string, string>(response.Headers), Body = response.Body };

        public IdempotentResponse ToResponse() => new(Status, Headers, Body);
    }
}
