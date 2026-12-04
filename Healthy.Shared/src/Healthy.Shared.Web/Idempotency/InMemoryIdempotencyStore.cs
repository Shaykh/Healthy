using Healthy.Shared.Infrastructure.Caching;

namespace Healthy.Shared.Web.Idempotency;

/// <summary>
/// Magasin d'idempotence en mémoire, verrouillé (D8) : réservation atomique pour une <b>instance unique</b> du service. Sans Redis (développement,
/// tests), il suffit ; avec plusieurs instances, il faut <c>Redis:ConnectionString</c> pour que la réservation soit partagée.
/// </summary>
public sealed class InMemoryIdempotencyStore : IIdempotencyStore
{
    private readonly Dictionary<string, Entry> _entries = [];
    private readonly object _gate = new();
    private readonly TimeProvider _time;

    /// <summary>Crée le magasin ; <paramref name="time"/> sert à l'expiration des entrées.</summary>
    public InMemoryIdempotencyStore(TimeProvider time) => _time = time;

    /// <inheritdoc />
    public Task<IdempotencyReservation> TryReserveAsync(string key, string fingerprint, TimeSpan reservationTtl, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            var now = _time.GetUtcNow();
            PurgeExpired(now);

            if (_entries.TryGetValue(key, out var existing))
            {
                if (!string.Equals(existing.Fingerprint, fingerprint, StringComparison.Ordinal))
                    return Task.FromResult(new IdempotencyReservation(IdempotencyOutcome.FingerprintMismatch));

                return Task.FromResult(existing.Response is not null
                    ? new IdempotencyReservation(IdempotencyOutcome.Completed, Response: existing.Response)
                    : new IdempotencyReservation(IdempotencyOutcome.InProgress));
            }

            var token = Guid.NewGuid().ToString("N");
            _entries[key] = new Entry(fingerprint, token, now + reservationTtl, null);
            return Task.FromResult(new IdempotencyReservation(IdempotencyOutcome.Reserved, token));
        }
    }

    /// <inheritdoc />
    public Task CompleteAsync(string key, string token, IdempotentResponse response, TimeSpan retention, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue(key, out var existing) && existing.Token == token && existing.Response is null)
                _entries[key] = existing with { ExpiresAt = _time.GetUtcNow() + retention, Response = response };
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ReleaseAsync(string key, string token, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue(key, out var existing) && existing.Token == token && existing.Response is null)
                _entries.Remove(key);
        }

        return Task.CompletedTask;
    }

    private void PurgeExpired(DateTimeOffset now)
    {
        foreach (var expired in _entries.Where(pair => pair.Value.ExpiresAt <= now).Select(pair => pair.Key).ToList())
            _entries.Remove(expired);
    }

    private sealed record Entry(string Fingerprint, string Token, DateTimeOffset ExpiresAt, IdempotentResponse? Response);
}
