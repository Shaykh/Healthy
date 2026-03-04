using System.Collections.Concurrent;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// In-memory implementation of <see cref="IProcessedMessageStore"/>.
/// Suitable for single-instance consumers; for multiple instances use a distributed store (e.g. Redis).
/// Entries are evicted after the default TTL to avoid unbounded growth.
/// </summary>
public sealed class ProcessedMessageStoreInMemory : IProcessedMessageStore
{
    private static readonly TimeSpan DefaultTtl = TimeSpan.FromHours(24);
    private readonly ConcurrentDictionary<string, DateTimeOffset> _processed = new();

    public bool HasBeenProcessed(string messageId)
    {
        if (string.IsNullOrEmpty(messageId)) return false;
        if (!_processed.TryGetValue(messageId, out var expiresAt)) return false;
        if (DateTimeOffset.UtcNow >= expiresAt)
        {
            _processed.TryRemove(messageId, out _);
            return false;
        }
        return true;
    }

    /// <inheritdoc />
    public bool TryClaim(string messageId, TimeSpan? ttl = null)
    {
        if (string.IsNullOrEmpty(messageId)) return false;
        var expiresAt = DateTimeOffset.UtcNow.Add(ttl ?? DefaultTtl);
        return _processed.TryAdd(messageId, expiresAt);
    }

    /// <inheritdoc />
    public void RemoveClaim(string messageId)
    {
        if (string.IsNullOrEmpty(messageId)) return;
        _processed.TryRemove(messageId, out _);
    }

    public void MarkProcessed(string messageId, TimeSpan? ttl = null)
    {
        if (string.IsNullOrEmpty(messageId)) return;
        var expiresAt = DateTimeOffset.UtcNow.Add(ttl ?? DefaultTtl);
        _processed[messageId] = expiresAt;
    }
}
