using Healthy.Appointment.Domain.Events;
using MediatR;

namespace Healthy.Appointment.Application.Common;

/// <summary>
/// Wrapper that bridges IDomainEvent (pure domain) with MediatR's INotification.
/// This allows domain events to remain pure while still using MediatR for dispatching.
/// This class is in the Application layer to avoid Infrastructure dependencies in Application.
/// </summary>
/// <typeparam name="T">The domain event type.</typeparam>
public sealed record DomainEventNotification<T>(T DomainEvent) : INotification
    where T : IDomainEvent;
