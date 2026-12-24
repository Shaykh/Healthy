using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Domain.Booking;

/// <summary>
/// Inscription à la liste d'attente d'un praticien (table <c>WaitlistEntries</c>, D12, RG-040), pour un patient (soi ou une personne à charge). Sous RLS <b>par patient</b> (V13) : aucun
/// établissement, l'inscription est par praticien. L'inscription expire à <see cref="WantedTo"/>.
/// </summary>
public sealed class WaitlistEntry : Entity, IPatientScoped
{
    /// <summary>Inscription active.</summary>
    public const string ActiveStatus = "active";

    /// <summary>Inscription retirée par le patient.</summary>
    public const string RemovedStatus = "removed";

    /// <summary>Inscription satisfaite par une réservation.</summary>
    public const string FulfilledStatus = "fulfilled";

    private WaitlistEntry()
    {
    }

    /// <inheritdoc />
    public Guid PatientId { get; private set; }

    /// <summary>Patient qui a inscrit (le responsable pour une personne à charge) : destinataire des SMS d'offre (RG-039).</summary>
    public Guid RegisteredByPatientId { get; private set; }

    /// <summary>Praticien suivi.</summary>
    public Guid ProfessionalId { get; private set; }

    /// <summary>Nom affiché du praticien, figé à l'inscription.</summary>
    public string ProfessionalDisplayName { get; private set; } = string.Empty;

    /// <summary>Début de la fenêtre souhaitée (UTC), ou <see langword="null"/>.</summary>
    public DateTime? WantedFrom { get; private set; }

    /// <summary>Fin de la fenêtre souhaitée (UTC) : l'inscription expire à cet instant ; <see langword="null"/> sans terme.</summary>
    public DateTime? WantedTo { get; private set; }

    /// <summary><see cref="ActiveStatus"/>, <see cref="RemovedStatus"/> ou <see cref="FulfilledStatus"/>.</summary>
    public string Status { get; private set; } = ActiveStatus;

    /// <summary>Inscription active et non expirée à l'instant donné.</summary>
    public bool IsActiveAt(DateTime nowUtc) => Status == ActiveStatus && (WantedTo is null || WantedTo > nowUtc);

    /// <summary>Le créneau commençant à <paramref name="start"/> est dans la fenêtre souhaitée.</summary>
    public bool Wants(DateTime start) => (WantedFrom is null || start >= WantedFrom) && (WantedTo is null || start <= WantedTo);

    /// <summary>Crée une inscription (fenêtre cohérente : <c>wantedTo</c> futur et postérieur à <c>wantedFrom</c>).</summary>
    public static Result<WaitlistEntry> Create(Guid patientId, Guid registeredByPatientId, Guid professionalId, string professionalDisplayName, DateTime? wantedFrom, DateTime? wantedTo, DateTime now)
    {
        if (wantedTo is { } to && to <= now)
            return Result.Failure<WaitlistEntry>(BookingErrors.InvalidWaitlistWindow("The end of the wished window must be in the future."));
        if (wantedFrom is { } from && wantedTo is { } end && end <= from)
            return Result.Failure<WaitlistEntry>(BookingErrors.InvalidWaitlistWindow("The end of the wished window must be after its start."));

        return Result.Success(new WaitlistEntry
        {
            PatientId = patientId,
            RegisteredByPatientId = registeredByPatientId,
            ProfessionalId = professionalId,
            ProfessionalDisplayName = professionalDisplayName,
            WantedFrom = wantedFrom is null ? null : DateTime.SpecifyKind(wantedFrom.Value, DateTimeKind.Utc),
            WantedTo = wantedTo is null ? null : DateTime.SpecifyKind(wantedTo.Value, DateTimeKind.Utc)
        });
    }

    /// <summary>Retire l'inscription.</summary>
    public void Remove() => Status = RemovedStatus;

    /// <summary>Marque l'inscription comme satisfaite par une réservation.</summary>
    public void Fulfil() => Status = FulfilledStatus;
}
