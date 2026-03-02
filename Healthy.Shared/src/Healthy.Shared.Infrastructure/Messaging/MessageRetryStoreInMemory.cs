using System.Collections.Concurrent;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// In-memory implementation of <see cref="IMessageRetryStore"/>.
/// Entries are kept until removed or process restart; consider periodic cleanup for long-running processes.
/// </summary>
public sealed class MessageRetryStoreInMemory : IMessageRetryStore
{
    private readonly ConcurrentDictionary<string, int> _attempts = new();

    public int GetAttemptCount(string messageId)
    {
        if (string.IsNullOrEmpty(messageId)) return 0;
        return _attempts.TryGetValue(messageId, out var count) ? count : 0;
    }

    public void IncrementAttempt(string messageId)
    {
        if (string.IsNullOrEmpty(messageId)) return;
        _attempts.AddOrUpdate(messageId, 1, (_, count) => count + 1);
    }

    public void Remove(string messageId)
    {
        if (string.IsNullOrEmpty(messageId)) return;
        _attempts.TryRemove(messageId, out _);
    }
}
