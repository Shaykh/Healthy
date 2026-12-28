using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.Booking;

/// <summary>
/// Passe de la tâche périodique des offres (D12). Sous la portée système et dans la transaction de <see cref="IWaitlistOfferGate"/> : les offres ouvertes échues sont verrouillées
/// (<c>SKIP LOCKED</c>, une seule instance traite chaque offre), marquées échues ; si le créneau est encore libre et à venir, il est offert au candidat suivant.
/// </summary>
public sealed class WaitlistOfferExpiryService(
    IWaitlistOfferGate gate,
    IWaitlistRepository waitlist,
    IProfessionalWindowsReader windows,
    IWaitlistOfferService offers,
    IAppointmentSystemAccess systemAccess,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    ILogger<WaitlistOfferExpiryService> logger)
{
    /// <summary>Nombre maximal d'offres traitées par passe.</summary>
    public const int BatchSize = 50;

    /// <summary>Exécute une passe ; rend le nombre d'offres échues traitées.</summary>
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        using var scope = systemAccess.Begin(AppointmentSystemReason.WaitlistOfferTask);
        var attempted = new List<Guid>();
        var processed = 0;

        // Une transaction par offre : l'échec de l'une n'annule pas les autres (REV-16-004) ; elle reste ouverte et sera reprise à la passe suivante.
        while (attempted.Count < BatchSize)
        {
            Guid? current = null;
            try
            {
                var count = await gate.RunAsync(async ct =>
                {
                    var now = clock.GetUtcNow().UtcDateTime;
                    var offer = (await waitlist.ClaimExpiredOffersAsync(now, 1, [.. attempted], ct)).FirstOrDefault();
                    if (offer is null)
                        return 0;

                    current = offer.Id;
                    await PassOnAsync(offer, now, ct);
                    await unitOfWork.SaveChangesAsync(ct);
                    return 1;
                }, cancellationToken);
                processed += count;
                if (count == 0 || current is null)
                    break;
            }
            catch (Exception exception) when (current is not null && exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Waitlist offer {OfferId} could not be processed", current);
            }

            attempted.Add(current!.Value);
        }

        if (processed > 0)
            logger.LogInformation("Waitlist offers expired: {Count}", processed);
        return processed;
    }

    private async Task PassOnAsync(WaitlistOffer offer, DateTime now, CancellationToken cancellationToken)
    {
        offer.Expire();
        var occupied = await windows.ListOccupiedPeriodsAsync(offer.ProfessionalId, offer.Start, offer.End, cancellationToken);
        if (occupied.Count > 0 || offer.Start <= now)
            return;

        var slot = new ReleasedSlot(offer.SlotEstablishmentId, offer.ProfessionalId, offer.SiteId, offer.ActId, offer.ActLabel, offer.SiteName, offer.Start, offer.End, null)
        {
            ReleaseId = offer.ReleaseId
        };
        await gate.UseEstablishmentAsync(offer.SlotEstablishmentId, cancellationToken);
        await offers.OfferAsync(slot, cancellationToken);
    }
}
