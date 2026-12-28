using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Domain.Agenda;

/// <summary>Projection de <c>directory.establishment-settings-changed</c> (table <c>booking_settings</c>, D4) : horizon et délai minimal de réservation (RG-030, RG-031). Une ligne par établissement.</summary>
public sealed class BookingSettings : Entity, IEstablishmentScoped
{
    private BookingSettings()
    {
    }

    /// <inheritdoc />
    public Guid EstablishmentId { get; private set; }

    /// <summary>Horizon de réservation (jours).</summary>
    public int BookingHorizonDays { get; private set; }

    /// <summary>Délai minimal avant un rendez-vous (heures).</summary>
    public int MinimumNoticeHours { get; private set; }

    /// <summary>Délai d'annulation gratuite (heures, RG-036) ; défaut 24.</summary>
    public int FreeCancellationHours { get; private set; } = 24;

    /// <summary>Paiement sur place autorisé (D5) ; sans lui, l'établissement n'est pas réservable en ligne avant l'itération 17.</summary>
    public bool OnSitePaymentAllowed { get; private set; } = true;

    /// <summary>Pourcentage d'acompte de l'établissement (D5, itération 17) ; 0 sans acompte.</summary>
    public int DepositPercent { get; private set; }

    /// <summary>Établissement suspendu (<c>directory.establishment-suspended</c>, D10) : plus de réservation.</summary>
    public bool Suspended { get; private set; }

    /// <summary>Fin prévue de la suspension, ou <see langword="null"/> sans terme.</summary>
    public DateTime? SuspendedUntil { get; private set; }

    /// <summary>Date (UTC) du dernier événement de suspension appliqué.</summary>
    public DateTime SuspensionEventAt { get; private set; }

    /// <summary>Numéro de la version reçue : une version plus ancienne est ignorée.</summary>
    public int Version { get; private set; }

    /// <summary>Crée la projection des paramètres d'un établissement.</summary>
    public static BookingSettings Create(Guid establishmentId, int horizonDays, int minimumNoticeHours, int version, int freeCancellationHours = 24, bool onSitePaymentAllowed = true, int depositPercent = 0) =>
        new()
        {
            EstablishmentId = establishmentId,
            BookingHorizonDays = horizonDays,
            MinimumNoticeHours = minimumNoticeHours,
            Version = version,
            FreeCancellationHours = freeCancellationHours,
            OnSitePaymentAllowed = onSitePaymentAllowed,
            DepositPercent = depositPercent
        };

    /// <summary>Applique une version ; une version plus ancienne que l'état courant est ignorée (rejeu et désordre sans effet).</summary>
    /// <returns><see langword="true"/> si la version a été appliquée.</returns>
    public bool Apply(int horizonDays, int minimumNoticeHours, int version, int freeCancellationHours = 24, bool onSitePaymentAllowed = true, int depositPercent = 0)
    {
        if (version < Version)
            return false;

        BookingHorizonDays = horizonDays;
        MinimumNoticeHours = minimumNoticeHours;
        FreeCancellationHours = freeCancellationHours;
        OnSitePaymentAllowed = onSitePaymentAllowed;
        DepositPercent = depositPercent;
        Version = version;
        UpdatedAt = DateTime.UtcNow;
        return true;
    }

    /// <summary>L'établissement est suspendu à l'instant donné (la suspension sans terme dure jusqu'à nouvel ordre).</summary>
    public bool IsSuspendedAt(DateTime nowUtc) => Suspended && (SuspendedUntil is null || SuspendedUntil > nowUtc);

    /// <summary>Applique une suspension ; un événement plus ancien que le dernier appliqué est ignoré.</summary>
    /// <returns><see langword="true"/> si l'état a été appliqué.</returns>
    public bool ApplySuspension(DateTime? until, DateTime occurredAt)
    {
        if (SuspensionEventAt != default && occurredAt < SuspensionEventAt)
            return false;

        Suspended = true;
        SuspendedUntil = until;
        SuspensionEventAt = occurredAt;
        UpdatedAt = DateTime.UtcNow;
        return true;
    }
}
