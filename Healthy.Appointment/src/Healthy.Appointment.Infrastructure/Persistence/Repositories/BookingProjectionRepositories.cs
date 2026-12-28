using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Appointment.Infrastructure.Persistence.Repositories;

/// <summary>Fiches publiées, hors RLS (D8).</summary>
public sealed class ListingRepository(AppointmentDbContext context) : IListingRepository
{
    /// <inheritdoc />
    public Task<ListingEntry?> GetAsync(string kind, Guid targetId, CancellationToken cancellationToken = default) =>
        context.Listings.FirstOrDefaultAsync(l => l.Kind == kind && l.TargetId == targetId, cancellationToken);

    /// <inheritdoc />
    public async Task AddAsync(ListingEntry entry, CancellationToken cancellationToken = default) => await context.Listings.AddAsync(entry, cancellationToken);
}

/// <summary>Consentements et profils des contrôles de réservation (hors RLS, US-003 c1, US-005 c1).</summary>
public sealed class BookingEligibilityRepository(AppointmentDbContext context) : IBookingEligibilityRepository
{
    public Task<bool> HasActiveConsentAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        context.BookingConsents.AnyAsync(c => c.PatientId == patientId && !c.Revoked, cancellationToken);

    public async Task<BookingConsent?> GetConsentAsync(Guid consentId, CancellationToken cancellationToken = default) =>
        await context.BookingConsents.FindAsync([consentId], cancellationToken);

    public async Task AddConsentAsync(BookingConsent consent, CancellationToken cancellationToken = default) => await context.BookingConsents.AddAsync(consent, cancellationToken);

    public async Task RemoveConsentsAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        context.BookingConsents.RemoveRange(await context.BookingConsents.Where(c => c.PatientId == patientId).ToListAsync(cancellationToken));

    public async Task<BookingProfile?> GetProfileAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        await context.BookingProfiles.FindAsync([patientId], cancellationToken);

    public async Task AddProfileAsync(BookingProfile profile, CancellationToken cancellationToken = default) => await context.BookingProfiles.AddAsync(profile, cancellationToken);
}

/// <summary>
/// Liste d'attente et offres (D12). Toutes les lectures ignorent le filtre global (patient actif seul) : la RLS patient, avec les personnes à charge, borne la lecture ;
/// les lectures « système » ne rendent rien hors d'une portée <c>appointment_system</c> ouverte.
/// </summary>
public sealed class WaitlistRepository(AppointmentDbContext context) : IWaitlistRepository
{
    /// <inheritdoc />
    public async Task AddAsync(WaitlistEntry entry, CancellationToken cancellationToken = default) => await context.WaitlistEntries.AddAsync(entry, cancellationToken);

    /// <inheritdoc />
    public async Task AddOfferAsync(WaitlistOffer offer, CancellationToken cancellationToken = default) => await context.WaitlistOffers.AddAsync(offer, cancellationToken);

    /// <inheritdoc />
    public Task<WaitlistEntry?> GetEntryAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.WaitlistEntries.IgnoreQueryFilters().FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<WaitlistEntry>> ListActiveEntriesAsync(IReadOnlyCollection<Guid> patientIds, DateTime now, CancellationToken cancellationToken = default) =>
        await context.WaitlistEntries.IgnoreQueryFilters()
            .Where(e => patientIds.Contains(e.PatientId) && e.Status == WaitlistEntry.ActiveStatus && (e.WantedTo == null || e.WantedTo > now))
            .OrderByDescending(e => e.CreatedAt).ToListAsync(cancellationToken);

    /// <inheritdoc />
    public Task<WaitlistEntry?> GetActiveEntryAsync(Guid patientId, Guid professionalId, DateTime now, CancellationToken cancellationToken = default) =>
        context.WaitlistEntries.IgnoreQueryFilters().FirstOrDefaultAsync(
            e => e.PatientId == patientId && e.ProfessionalId == professionalId && e.Status == WaitlistEntry.ActiveStatus && (e.WantedTo == null || e.WantedTo > now), cancellationToken);

    /// <inheritdoc />
    public Task<WaitlistEntry?> GetStoredActiveEntryAsync(Guid patientId, Guid professionalId, CancellationToken cancellationToken = default) =>
        context.WaitlistEntries.IgnoreQueryFilters().FirstOrDefaultAsync(
            e => e.PatientId == patientId && e.ProfessionalId == professionalId && e.Status == WaitlistEntry.ActiveStatus, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<WaitlistEntry>> ListStoredActiveEntriesAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        await context.WaitlistEntries.IgnoreQueryFilters().Where(e => e.PatientId == patientId && e.Status == WaitlistEntry.ActiveStatus).ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<WaitlistOffer>> ListOpenOffersForSlotAsync(Guid slotId, CancellationToken cancellationToken = default) =>
        await context.WaitlistOffers.IgnoreQueryFilters().Where(o => o.SlotId == slotId && o.Status == WaitlistOffer.OpenStatus).ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<WaitlistOffer>> ListOpenOffersOfPatientAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        await context.WaitlistOffers.IgnoreQueryFilters().Where(o => o.PatientId == patientId && o.Status == WaitlistOffer.OpenStatus).ToListAsync(cancellationToken);

    /// <inheritdoc />
    public Task<WaitlistOffer?> GetOfferAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.WaitlistOffers.IgnoreQueryFilters().FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

    /// <inheritdoc />
    public Task<WaitlistOffer?> GetConsumedOfferAsync(Guid patientId, Guid slotId, CancellationToken cancellationToken = default) =>
        context.WaitlistOffers.IgnoreQueryFilters()
            .Where(o => o.PatientId == patientId && o.SlotId == slotId && o.Status == WaitlistOffer.ConsumedStatus)
            .OrderByDescending(o => o.CreatedAt).FirstOrDefaultAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<WaitlistEntry>> ListCandidatesAsync(Guid professionalId, DateTime start, Guid slotId, Guid releaseId, DateTime now, CancellationToken cancellationToken = default) =>
        await context.WaitlistEntries.IgnoreQueryFilters()
            .Where(e => e.ProfessionalId == professionalId && e.Status == WaitlistEntry.ActiveStatus
                && (e.WantedTo == null || e.WantedTo > now)
                && (e.WantedFrom == null || e.WantedFrom <= start) && (e.WantedTo == null || e.WantedTo >= start)
                && !context.WaitlistOffers.IgnoreQueryFilters().Any(o => o.EntryId == e.Id && o.SlotId == slotId && o.ReleaseId == releaseId))
            .OrderBy(e => e.CreatedAt).ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<WaitlistOffer>> ClaimExpiredOffersAsync(DateTime now, int limit, IReadOnlyCollection<Guid> excluded, CancellationToken cancellationToken = default) =>
        await context.WaitlistOffers
            .FromSql($"""SELECT * FROM "WaitlistOffers" WHERE "Status" = 'open' AND "ExpiresAt" <= {now} AND NOT ("Id" = ANY({excluded.ToArray()})) ORDER BY "ExpiresAt" LIMIT {limit} FOR UPDATE SKIP LOCKED""")
            .IgnoreQueryFilters()
            .ToListAsync(cancellationToken);
}

/// <summary>Personnes à charge d'un responsable, lues dans la projection <c>guardianships</c>.</summary>
public sealed class GuardianshipDirectory(AppointmentDbContext context) : IGuardianshipDirectory
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> ListDependentIdsAsync(Guid guardianPatientId, CancellationToken cancellationToken = default) =>
        await context.Guardianships.Where(g => g.GuardianPatientId == guardianPatientId && g.RemovedAt == null).Select(g => g.DependentPatientId).Distinct().ToListAsync(cancellationToken);
}
