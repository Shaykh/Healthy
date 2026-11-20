using System.Collections.Concurrent;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Implémentation en mémoire de <see cref="IProcessedMessageStore"/>, réservée aux tests et à un usage explicite
/// (<c>WithProcessedMessageStore&lt;ProcessedMessageStoreInMemory&gt;()</c>) : elle n'est jamais enregistrée par défaut (D7),
/// car le claim est perdu au redémarrage et n'est pas partagé entre instances.
/// Les entrées expirent comme dans le magasin durable : claim « en cours » 5 min, message « traité » 7 jours. Comme lui, elle distingue
/// « en cours » et « traité » (REV-02-001).
/// </summary>
public sealed class ProcessedMessageStoreInMemory : IProcessedMessageStore
{
    private static readonly TimeSpan DefaultClaimTtl = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan DefaultProcessedTtl = TimeSpan.FromDays(7);

    /// <summary>Entrée du magasin ; l'égalité par valeur du <c>record</c> permet à <c>TryUpdate</c> de détecter une modification concurrente.</summary>
    private sealed record Entry(DateTimeOffset ExpiresAt, bool Processed);

    private readonly ConcurrentDictionary<string, Entry> _entries = new();

    /// <inheritdoc />
    public Task<bool> HasBeenProcessedAsync(string messageId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(messageId)) return Task.FromResult(false);
        if (!_entries.TryGetValue(messageId, out var entry)) return Task.FromResult(false);
        if (DateTimeOffset.UtcNow >= entry.ExpiresAt)
        {
            _entries.TryRemove(messageId, out _);
            return Task.FromResult(false);
        }
        return Task.FromResult(true);
    }

    /// <inheritdoc />
    public Task<ClaimResult> TryClaimAsync(string messageId, TimeSpan? ttl = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(messageId)) return Task.FromResult(ClaimResult.AlreadyProcessed);
        var now = DateTimeOffset.UtcNow;
        var claim = new Entry(now.Add(ttl ?? DefaultClaimTtl), Processed: false);

        // Boucle d'insertion ou de reprise d'un enregistrement expiré, sans verrou : TryUpdate n'aboutit que si la valeur lue n'a pas changé.
        while (true)
        {
            if (_entries.TryAdd(messageId, claim))
                return Task.FromResult(ClaimResult.Claimed);
            if (!_entries.TryGetValue(messageId, out var current))
                continue;
            if (current.ExpiresAt > now)
                return Task.FromResult(current.Processed ? ClaimResult.AlreadyProcessed : ClaimResult.InProgress);
            if (_entries.TryUpdate(messageId, claim, current))
                return Task.FromResult(ClaimResult.Claimed);
        }
    }

    /// <inheritdoc />
    public Task RemoveClaimAsync(string messageId, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(messageId))
            _entries.TryRemove(messageId, out _);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task MarkProcessedAsync(string messageId, TimeSpan? ttl = null, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(messageId))
            _entries[messageId] = new Entry(DateTimeOffset.UtcNow.Add(ttl ?? DefaultProcessedTtl), Processed: true);
        return Task.CompletedTask;
    }
}
