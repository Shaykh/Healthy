namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Read-only view of an outbox message for the processor (no entity tracking).
/// </summary>
public sealed record OutboxMessageRecord(Guid Id, string Exchange, string RoutingKey, string PayloadJson, string? TraceParent = null, string? TraceState = null);
