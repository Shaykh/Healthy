using System.Collections.Concurrent;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Implémentation en mémoire de <see cref="IProcessedMessageStore"/>, réservée aux tests et à un usage explicite
/// (<c>WithProcessedMessageStore&lt;ProcessedMessageStoreInMemory&gt;()</c>) : elle n'est jamais enregistrée par défaut (D7),
/// car le claim est perdu au redémarrage et n'est pas partagé entre instances.
/// Les entrées expirent comme dans le magasin durable : claim « en cours » 5 min, message « traité » 7 jours.
/// </summary>
public sealed class ProcessedMessageStoreInMemory : IProcessedMessageStore
{
    private static readonly TimeSpan DefaultClaimTtl = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan DefaultProcessedTtl = TimeSpan.FromDays(7);
    private readonly ConcurrentDictionary<string, DateTimeOffset> _processed = new();

    /// <inheritdoc />
    public Task<bool> HasBeenProcessedAsync(string messageId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(messageId)) return Task.FromResult(false);
        if (!_processed.TryGetValue(messageId, out var expiresAt)) return Task.FromResult(false);
        if (DateTimeOffset.UtcNow >= expiresAt)
        {
            _processed.TryRemove(messageId, out _);
            return Task.FromResult(false);
        }
        return Task.FromResult(true);
    }

    /// <inheritdoc />
    public Task<bool> TryClaimAsync(string messageId, TimeSpan? ttl = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(messageId)) return Task.FromResult(false);
        var now = DateTimeOffset.UtcNow;
        var expiresAt = now.Add(ttl ?? DefaultClaimTtl);

        // Boucle d'insertion ou de reprise d'un claim expiré, sans verrou : TryUpdate n'aboutit que si la valeur lue n'a pas changé.
        while (true)
        {
            if (_processed.TryAdd(messageId, expiresAt))
                return Task.FromResult(true);
            if (!_processed.TryGetValue(messageId, out var current))
                continue;
            if (current > now)
                return Task.FromResult(false);
            if (_processed.TryUpdate(messageId, expiresAt, current))
                return Task.FromResult(true);
        }
    }

    /// <inheritdoc />
    public Task RemoveClaimAsync(string messageId, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(messageId))
            _processed.TryRemove(messageId, out _);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task MarkProcessedAsync(string messageId, TimeSpan? ttl = null, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(messageId))
            _processed[messageId] = DateTimeOffset.UtcNow.Add(ttl ?? DefaultProcessedTtl);
        return Task.CompletedTask;
    }
}
