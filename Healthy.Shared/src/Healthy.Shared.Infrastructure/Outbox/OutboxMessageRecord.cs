namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Vue en lecture seule d'un message d'outbox pour le processeur (sans suivi d'entité).
/// </summary>
public sealed record OutboxMessageRecord(Guid Id, string Exchange, string RoutingKey, string PayloadJson, string? TraceParent = null, string? TraceState = null);
