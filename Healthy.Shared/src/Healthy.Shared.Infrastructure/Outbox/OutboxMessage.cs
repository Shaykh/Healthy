namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Entity for the transactional outbox. Stored in the same database as the bounded context;
/// a background processor publishes these to the message broker and marks them processed.
/// </summary>
public sealed class OutboxMessage
{
    public Guid Id { get; set; }
    public string Exchange { get; set; } = null!;
    public string RoutingKey { get; set; } = null!;
    public string EventTypeName { get; set; } = null!;
    public string PayloadJson { get; set; } = null!;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ProcessedAtUtc { get; set; }
    /// <summary>
    /// Number of failed publish attempts. When &lt; MaxPublishAttempts (if configured), the processor will retry.
    /// </summary>
    public int AttemptCount { get; set; }
    public string? Error { get; set; }
    /// <summary>W3C traceparent when the message was enqueued (for distributed tracing across outbox publish).</summary>
    public string? TraceParent { get; set; }
    /// <summary>W3C tracestate when the message was enqueued.</summary>
    public string? TraceState { get; set; }
    /// <summary>
    /// Fin du bail (UTC) pris par un processeur sur cette ligne. Tant qu'elle est dans le futur, aucune autre instance ne la réserve ;
    /// remise à null par <c>MarkProcessedAsync</c> et <c>MarkFailedAsync</c>. Null = ligne libre.
    /// </summary>
    public DateTime? LockedUntilUtc { get; set; }
    /// <summary>Identifiant de l'instance de processeur qui détient (ou a détenu en dernier) le bail ; informatif, utile à l'exploitation.</summary>
    public string? LockedBy { get; set; }
}
