using Healthy.Compliance.Application.DomainEvents.Handlers;
using Healthy.Compliance.Domain.Events;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Compliance;
using Moq;

namespace Healthy.Compliance.Application.Tests.DomainEvents;

public sealed class CoverageCatalogImportedEventHandlerTests
{
    [Fact]
    public async Task Given_ImportEvent_When_Handled_Then_OutboxReceivesIdentifiersAndDatesOnly()
    {
        var outbox = new Mock<IOutboxWriter>();
        var establishment = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var at = new DateTime(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc);
        var domainEvent = new CoverageCatalogImportedEvent(versionId, new DateOnly(2026, 12, 1), at, [establishment]);

        await new CoverageCatalogImportedEventHandler(outbox.Object).HandleAsync(domainEvent, CancellationToken.None);

        outbox.Verify(o => o.EnqueueAsync("compliance.coverage-catalog-imported",
            It.Is<CoverageCatalogImportedIntegrationEvent>(e =>
                e.VersionId == versionId && e.ReferenceDate == new DateOnly(2026, 12, 1) && e.ImportedAt == at && e.ConventionedEstablishmentIds.Single() == establishment),
            It.IsAny<CancellationToken>()), Times.Once);
    }
}
