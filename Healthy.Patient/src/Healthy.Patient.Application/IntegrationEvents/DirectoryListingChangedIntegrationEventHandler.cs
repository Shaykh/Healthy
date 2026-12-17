using Healthy.Patient.Domain.Favorites;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Directory;
using Microsoft.Extensions.Logging;

namespace Healthy.Patient.Application.IntegrationEvents;

/// <summary>
/// Consomme <c>directory.listing-changed</c> (file <c>patient.directory.listing-changed</c>) : met à jour la projection <c>directory_listings</c> (nom affiché, publication) qui sert les favoris (D8, RG-028).
/// Idempotent et indifférent à l'ordre : la ligne garde la date de l'événement appliqué et ignore un événement plus ancien. Données publiques seulement ; la table n'est pas sous RLS, le traitement
/// n'a donc besoin d'aucune portée système.
/// </summary>
public sealed class DirectoryListingChangedIntegrationEventHandler(
    IFavoriteRepository favorites,
    IUnitOfWork unitOfWork,
    ILogger<DirectoryListingChangedIntegrationEventHandler> logger) : IIntegrationEventHandler<DirectoryListingChangedIntegrationEvent>
{
    public async Task HandleAsync(DirectoryListingChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        if (!FavoriteKinds.IsKnown(integrationEvent.Kind) || integrationEvent.TargetId == Guid.Empty)
            throw new PermanentIntegrationEventException("directory.listing-changed carries an unknown target kind or an empty target.");

        var listing = await favorites.FindListingAsync(integrationEvent.Kind, integrationEvent.TargetId, cancellationToken);
        if (listing is null)
            await favorites.AddListingAsync(
                DirectoryListing.Create(integrationEvent.Kind, integrationEvent.TargetId, integrationEvent.DisplayName, integrationEvent.Published, integrationEvent.OccurredOn), cancellationToken);
        else if (!listing.Apply(integrationEvent.DisplayName, integrationEvent.Published, integrationEvent.OccurredOn))
        {
            logger.LogInformation("Stale directory.listing-changed ignored for {Kind} {TargetId}.", integrationEvent.Kind, integrationEvent.TargetId);
            return;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
