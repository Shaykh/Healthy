using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Domain;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Compliance;
using Microsoft.Extensions.Logging;

namespace Healthy.Directory.Application.IntegrationEvents;

/// <summary>
/// Projette <c>compliance.coverage-catalog-imported</c> (D9) : les établissements conventionnés du catalogue en vigueur alimentent la colonne <c>accepts_cmu</c>.
/// Seuls les établissements dont l'état change (ajoutés ou retirés) sont recalculés ; une version plus ancienne que celle en vigueur est ignorée.
/// </summary>
public sealed class CoverageCatalogImportedIntegrationEventHandler(
    ISearchProjectionRepository projections,
    IUnitOfWork unitOfWork,
    ISearchProjector projector,
    ILogger<CoverageCatalogImportedIntegrationEventHandler> logger) : IIntegrationEventHandler<CoverageCatalogImportedIntegrationEvent>
{
    public async Task HandleAsync(CoverageCatalogImportedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var state = await projections.GetCoverageStateAsync(cancellationToken);
        HashSet<Guid> previous;
        if (state is null)
        {
            previous = [];
            await projections.AddCoverageStateAsync(
                CoverageCatalogState.Create(integrationEvent.VersionId, integrationEvent.ImportedAt, integrationEvent.ConventionedEstablishmentIds), cancellationToken);
        }
        else
        {
            previous = state.ConventionedEstablishmentIds.ToHashSet();
            if (!state.Apply(integrationEvent.VersionId, integrationEvent.ImportedAt, integrationEvent.ConventionedEstablishmentIds))
            {
                logger.LogInformation("Coverage catalogue {VersionId} is older than the current one; ignored.", integrationEvent.VersionId);
                return;
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var current = integrationEvent.ConventionedEstablishmentIds.ToHashSet();
        var changed = new HashSet<Guid>(previous);
        changed.SymmetricExceptWith(current);
        foreach (var establishmentId in changed)
            await projector.RebuildEstablishmentAsync(establishmentId, cancellationToken);
    }
}
