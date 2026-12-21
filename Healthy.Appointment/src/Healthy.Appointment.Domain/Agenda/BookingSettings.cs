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

    /// <summary>Numéro de la version reçue : une version plus ancienne est ignorée.</summary>
    public int Version { get; private set; }

    /// <summary>Crée la projection des paramètres d'un établissement.</summary>
    public static BookingSettings Create(Guid establishmentId, int horizonDays, int minimumNoticeHours, int version) =>
        new() { EstablishmentId = establishmentId, BookingHorizonDays = horizonDays, MinimumNoticeHours = minimumNoticeHours, Version = version };

    /// <summary>Applique une version ; une version plus ancienne que l'état courant est ignorée (rejeu et désordre sans effet).</summary>
    /// <returns><see langword="true"/> si la version a été appliquée.</returns>
    public bool Apply(int horizonDays, int minimumNoticeHours, int version)
    {
        if (version < Version)
            return false;

        BookingHorizonDays = horizonDays;
        MinimumNoticeHours = minimumNoticeHours;
        Version = version;
        UpdatedAt = DateTime.UtcNow;
        return true;
    }
}
