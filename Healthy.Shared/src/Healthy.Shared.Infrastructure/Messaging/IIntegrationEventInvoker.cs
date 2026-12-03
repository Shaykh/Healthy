using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.IntegrationEvents;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Invoker typé des handlers d'événements d'intégration. Construit une fois par type d'événement au démarrage ; évite la réflexion sur le chemin chaud des messages.
/// </summary>
public interface IIntegrationEventInvoker
{
    /// <summary>
    /// Résout le handler dans la portée et appelle <c>HandleAsync</c> avec l'événement désérialisé.
    /// </summary>
    Task InvokeAsync(IServiceProvider scope, object integrationEvent, CancellationToken cancellationToken = default);
}

/// <summary>
/// Invoker d'un type d'événement précis. Résout <see cref="IIntegrationEventHandler{TEvent}"/> dans la portée et appelle <c>HandleAsync</c>.
/// </summary>
internal sealed class IntegrationEventInvoker<TEvent> : IIntegrationEventInvoker
    where TEvent : IntegrationEvent
{
    /// <inheritdoc />
    public async Task InvokeAsync(IServiceProvider scope, object integrationEvent, CancellationToken cancellationToken = default)
    {
        var typed = (TEvent)integrationEvent;
        var handler = scope.GetRequiredService<IIntegrationEventHandler<TEvent>>();
        // La corrélation du message reçu est reprise par les événements que le gestionnaire produit (REV-09-006).
        using (CorrelationIdContext.Use(typed.CorrelationId))
        {
            await handler.HandleAsync(typed, cancellationToken);
        }
    }
}
