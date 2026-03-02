namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Tracks how many times a message has been attempted for retry/DLQ logic.
/// When attempt count reaches the configured max, the message should be nack'd without requeue (sent to DLQ).
/// </summary>
public interface IMessageRetryStore
{
    /// <summary>
    /// Gets the current attempt count for the message (0 = first delivery).
    /// </summary>
    int GetAttemptCount(string messageId);

    /// <summary>
    /// Increments the attempt count. Call when the handler fails and the message will be requeued.
    /// </summary>
    void IncrementAttempt(string messageId);

    /// <summary>
    /// Removes the attempt count (e.g. after success or when message is sent to DLQ). Optional; avoids unbounded growth.
    /// </summary>
    void Remove(string messageId);
}
