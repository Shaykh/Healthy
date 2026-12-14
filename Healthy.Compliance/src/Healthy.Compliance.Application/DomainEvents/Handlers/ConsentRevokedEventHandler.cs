using Healthy.Compliance.Domain.Events;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.IntegrationEvents.Compliance;

namespace Healthy.Compliance.Application.DomainEvents.Handlers;

/// <summary>Publie <c>compliance.consent-revoked</c> par l'outbox, dans la transaction du retrait ; <c>GrantedByPatientId</c> reste le patient qui avait accordé le consentement.</summary>
public sealed class ConsentRevokedEventHandler(IOutboxWriter outboxWriter) : IDomainEventHandler<ConsentRevokedEvent>
{
    /// <summary>Routing key de l'événement.</summary>
    public const string RoutingKey = "compliance.consent-revoked";

    public async Task HandleAsync(ConsentRevokedEvent domainEvent, CancellationToken cancellationToken)
    {
        var integrationEvent = new ConsentRevokedIntegrationEvent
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
