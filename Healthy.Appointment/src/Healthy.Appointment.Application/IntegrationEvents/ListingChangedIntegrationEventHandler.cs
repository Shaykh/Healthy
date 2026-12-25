using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Directory;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.IntegrationEvents;

/// <summary>
/// Projette <c>directory.listing-changed</c> dans <c>Listings</c> (D8) : fiche publiée d'un praticien ou d'un établissement, condition des créneaux et de la réservation. Idempotent ;
/// un événement plus ancien que le dernier appliqué est ignoré.
/// </summary>
public sealed class ListingChangedIntegrationEventHandler(IListingRepository listings, IUnitOfWork unitOfWork, ILogger<ListingChangedIntegrationEventHandler> logger)
    : IIntegrationEventHandler<DirectoryListingChangedIntegrationEvent>
{
    public async Task HandleAsync(DirectoryListingChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var entry = await listings.GetAsync(integrationEvent.Kind, integrationEvent.TargetId, cancellationToken);
        if (entry is null)
        {
            await listings.AddAsync(
                new ListingEntry { Kind = integrationEvent.Kind, TargetId = integrationEvent.TargetId, DisplayName = integrationEvent.DisplayName, Published = integrationEvent.Published, LastEventAt = integrationEvent.OccurredOn },
                cancellationToken);
        }
        else if (integrationEvent.OccurredOn < entry.LastEventAt)
        {
            logger.LogInformation("Listing event for {Kind} {TargetId} is older than the current state; ignored.", integrationEvent.Kind, integrationEvent.TargetId);
            return;
        }
        else
        {
            entry.DisplayName = integrationEvent.DisplayName;
            entry.Published = integrationEvent.Published;
            entry.LastEventAt = integrationEvent.OccurredOn;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
