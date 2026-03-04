using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Typed invoker for integration event handlers. Built once per event type at startup; avoids reflection on the message hot path.
/// </summary>
public interface IIntegrationEventInvoker
{
    /// <summary>
    /// Resolves the handler from the scope and invokes HandleAsync with the deserialized event.
    /// </summary>
    Task InvokeAsync(IServiceProvider scope, object integrationEvent, CancellationToken cancellationToken = default);
}

/// <summary>
/// Invoker for a specific event type. Resolves <see cref="IIntegrationEventHandler{TEvent}"/> from scope and calls HandleAsync.
/// </summary>
internal sealed class IntegrationEventInvoker<TEvent> : IIntegrationEventInvoker
    where TEvent : IntegrationEvent
{
    /// <inheritdoc />
    public async Task InvokeAsync(IServiceProvider scope, object integrationEvent, CancellationToken cancellationToken = default)
    {
        var handler = scope.GetRequiredService<IIntegrationEventHandler<TEvent>>();
        await handler.HandleAsync((TEvent)integrationEvent, cancellationToken);
    }
}
