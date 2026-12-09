using Healthy.Compliance.Domain;
using Healthy.Compliance.Domain.Events;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.IntegrationEvents.Compliance;

namespace Healthy.Compliance.Application.DomainEvents.Handlers;

/// <summary>Publie <c>compliance.verification-document-added</c> par l'outbox, dans la transaction du dépôt (identifiants et type seulement).</summary>
public sealed class VerificationDocumentAddedEventHandler(IOutboxWriter outboxWriter) : IDomainEventHandler<VerificationDocumentAddedEvent>
{
    /// <summary>Routing key de l'événement.</summary>
    public const string RoutingKey = "compliance.verification-document-added";

    public async Task HandleAsync(VerificationDocumentAddedEvent domainEvent, CancellationToken cancellationToken)
    {
        var integrationEvent = new VerificationDocumentAddedIntegrationEvent
        {
            DocumentId = domainEvent.DocumentId,
            SubjectKind = domainEvent.SubjectKind,
            SubjectId = domainEvent.SubjectId,
            Kind = domainEvent.Kind,
            // Pour un justificatif d'établissement, l'enveloppe désigne l'établissement : le consommateur positionne ce contexte avant d'écrire.
            EstablishmentId = domainEvent.SubjectKind == SubjectKinds.Establishment ? domainEvent.SubjectId : null,
            OccurredOn = domainEvent.OccurredOn
        };

        await outboxWriter.EnqueueAsync(RoutingKey, integrationEvent, cancellationToken);
    }
}
