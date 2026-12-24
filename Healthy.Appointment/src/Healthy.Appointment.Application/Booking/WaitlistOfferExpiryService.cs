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
        return await gate.RunAsync(async ct =>
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var expired = await waitlist.ClaimExpiredOffersAsync(now, BatchSize, ct);
            foreach (var offer in expired)
            {
                offer.Expire();
                var occupied = await windows.ListOccupiedPeriodsAsync(offer.ProfessionalId, offer.Start, offer.End, ct);
                if (occupied.Count > 0 || offer.Start <= now)
                    continue;

                await offers.OfferAsync(
                    new ReleasedSlot(offer.SlotEstablishmentId, offer.ProfessionalId, offer.SiteId, offer.ActId, offer.ActLabel, offer.SiteName, offer.Start, offer.End, null), ct);
            }

            await unitOfWork.SaveChangesAsync(ct);
            if (expired.Count > 0)
                logger.LogInformation("Waitlist offers expired: {Count}", expired.Count);
            return expired.Count;
        }, cancellationToken);
    }
}
