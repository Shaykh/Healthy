using Healthy.Shared.Domain.Events;
using MediatR;

namespace Healthy.Shared.Application.Common;

/// <summary>
/// Wrapper that bridges IDomainEvent (pure domain) with MediatR's INotification.
/// </summary>
/// <typeparam name="T">The domain event type.</typeparam>
public sealed record DomainEventNotification<T>(T DomainEvent) : INotification
    where T : IDomainEvent;
