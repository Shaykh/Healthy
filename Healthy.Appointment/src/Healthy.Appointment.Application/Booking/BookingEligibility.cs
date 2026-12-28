using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Application.Booking;

/// <summary>
/// Contrôles préalables à une réservation, sur les projections locales (aucun appel à un autre service). Fermés par défaut : sans information, le refus. Appelés après le contrôle de
/// portée et avant toute écriture.
/// </summary>
public interface IBookingEligibility
{
    /// <summary><c>appointment.consent_required</c> si l'appelant n'a pas de consentement au traitement des données en vigueur (US-005 c1).</summary>
    Task<Result> CheckConsentAsync(Guid callerPatientId, CancellationToken cancellationToken = default);

    /// <summary><c>appointment.profile_incomplete</c> si le profil du patient concerné est incomplet ou inconnu (US-003 c1).</summary>
    Task<Result> CheckProfileAsync(Guid patientId, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class BookingEligibility(IBookingEligibilityRepository repository) : IBookingEligibility
{
    public async Task<Result> CheckConsentAsync(Guid callerPatientId, CancellationToken cancellationToken = default) =>
        await repository.HasActiveConsentAsync(callerPatientId, cancellationToken) ? Result.Success() : Result.Failure(BookingErrors.ConsentRequired());

    public async Task<Result> CheckProfileAsync(Guid patientId, CancellationToken cancellationToken = default)
    {
        var missing = (await repository.GetProfileAsync(patientId, cancellationToken))?.MissingFields;
        return missing is { Count: 0 } ? Result.Success() : Result.Failure(BookingErrors.ProfileIncomplete(missing ?? []));
    }
}
