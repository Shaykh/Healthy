using Healthy.Compliance.Domain.Events;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.IntegrationEvents.Compliance;

namespace Healthy.Compliance.Application.DomainEvents.Handlers;

/// <summary>Publie <c>compliance.coverage-catalog-imported</c> par l'outbox, dans la transaction de l'import (identifiants et dates seulement).</summary>
public sealed class CoverageCatalogImportedEventHandler(IOutboxWriter outboxWriter) : IDomainEventHandler<CoverageCatalogImportedEvent>
{
    /// <summary>Routing key de l'événement.</summary>
    public const string RoutingKey = "compliance.coverage-catalog-imported";

    public async Task HandleAsync(CoverageCatalogImportedEvent domainEvent, CancellationToken cancellationToken)
    {
        var integrationEvent = new CoverageCatalogImportedIntegrationEvent
        {
            VersionId = domainEvent.VersionId,
            ReferenceDate = domainEvent.ReferenceDate,
            ImportedAt = domainEvent.ImportedAt,
            ConventionedEstablishmentIds = domainEvent.ConventionedEstablishmentIds,
            OccurredOn = domainEvent.OccurredOn
        };
        await outboxWriter.EnqueueAsync(RoutingKey, integrationEvent, cancellationToken);
    }
}
