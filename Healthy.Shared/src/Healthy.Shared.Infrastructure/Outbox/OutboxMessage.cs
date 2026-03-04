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
    public string? Error { get; set; }
}
