using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;

namespace Healthy.Appointment.Application.IntegrationEvents;

/// <summary>
/// Projette les consentements au traitement des données (US-005 c1) ; les autres natures sont ignorées. Insensible à l'ordre et au rejeu : une ligne par consentement, retrait définitif.
/// </summary>
public sealed class BookingConsentProjection(IBookingEligibilityRepository repository, IUnitOfWork unitOfWork)
{
    /// <summary>Applique un octroi (<paramref name="revoked"/> faux) ou un retrait.</summary>
    public async Task ApplyAsync(Guid consentId, Guid patientId, string kind, bool revoked, CancellationToken cancellationToken = default)
    {
        if (kind != BookingConsent.DataProcessingKind || (await repository.GetProfileAsync(patientId, cancellationToken))?.Erased == true)
            return;

        var consent = await repository.GetConsentAsync(consentId, cancellationToken);
        if (consent is null)
            await repository.AddConsentAsync(new BookingConsent { ConsentId = consentId, PatientId = patientId, Revoked = revoked }, cancellationToken);
        else if (revoked && !consent.Revoked)
            consent.Revoked = true;
        else
            return;

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>
/// Projette les champs manquants du profil (US-003 c1). Un message sans <c>MissingFields</c> ne change rien (inconnu) ; un événement plus ancien que l'état est ignoré ; un patient
/// effacé n'est plus alimenté.
/// </summary>
public sealed class BookingProfileProjection(IBookingEligibilityRepository repository, IUnitOfWork unitOfWork)
{
    /// <summary>Applique l'état porté par un événement de Patient.</summary>
    public async Task ApplyAsync(Guid patientId, IReadOnlyList<string>? missingFields, DateTime occurredOn, CancellationToken cancellationToken = default)
    {
        if (missingFields is null)
            return;

        var profile = await repository.GetProfileAsync(patientId, cancellationToken);
        if (profile is null)
            await repository.AddProfileAsync(new BookingProfile { PatientId = patientId, MissingFields = [.. missingFields], LastEventAt = occurredOn }, cancellationToken);
        else if (profile.Erased || occurredOn < profile.LastEventAt)
            return;
        else
        {
            profile.MissingFields = [.. missingFields];
            profile.LastEventAt = occurredOn;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Efface consentements et profil d'un patient supprimé et pose la pierre tombale (rejouable).</summary>
    public async Task EraseAsync(Guid patientId, DateTime now, CancellationToken cancellationToken = default)
    {
        await repository.RemoveConsentsAsync(patientId, cancellationToken);
        var profile = await repository.GetProfileAsync(patientId, cancellationToken);
        if (profile is null)
        {
            profile = new BookingProfile { PatientId = patientId };
            await repository.AddProfileAsync(profile, cancellationToken);
        }

        profile.Erase(now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
