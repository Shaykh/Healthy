namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Configuration for the outbox processor (publish failure policy and polling).
/// Bind from "OutboxProcessor" configuration section.
/// </summary>
public sealed class OutboxProcessorOptions
{
    /// <summary>
    /// Maximum number of publish attempts per message. After this many failures the message is no longer retried (remains in outbox with Error set for ops).
    /// Default 0 = unlimited retries.
    /// </summary>
    public int MaxPublishAttempts { get; set; }

    /// <summary>
    /// Batch size when reading pending messages. Default 50.
    /// </summary>
    public int BatchSize { get; set; } = 50;

    /// <summary>
    /// Seconds between poll iterations. Default 5.
    /// </summary>
    public int IntervalSeconds { get; set; } = 5;
}
