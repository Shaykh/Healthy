using Healthy.Compliance.Domain.Events;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.IntegrationEvents.Compliance;

namespace Healthy.Compliance.Application.DomainEvents.Handlers;

/// <summary>Publie <c>compliance.consent-granted</c> par l'outbox, dans la transaction de l'octroi (identifiants, nature et version seulement).</summary>
public sealed class ConsentGrantedEventHandler(IOutboxWriter outboxWriter) : IDomainEventHandler<ConsentGrantedEvent>
{
    /// <summary>Routing key de l'événement.</summary>
    public const string RoutingKey = "compliance.consent-granted";

    public async Task HandleAsync(ConsentGrantedEvent domainEvent, CancellationToken cancellationToken)
    {
        var integrationEvent = new ConsentGrantedIntegrationEvent
        {
            ConsentId = domainEvent.ConsentId,
            PatientId = domainEvent.PatientId,
            Kind = domainEvent.Kind,
            Version = domainEvent.Version,
            GrantedByPatientId = domainEvent.GrantedByPatientId,
            OccurredOn = domainEvent.OccurredOn
        };
        await outboxWriter.EnqueueAsync(RoutingKey, integrationEvent, cancellationToken);
    }
}
