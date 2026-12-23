using Healthy.Shared.Domain.Common;

namespace Healthy.Appointment.Domain.Agenda;

/// <summary>
/// Dernière prochaine disponibilité publiée par <c>appointment.slots-changed</c> pour un praticien et un site (table <c>next_availabilities</c>, D8). La table est créée
/// au point d'arrêt 2 ; sa logique (recalcul, publication au changement, tâche horaire) arrive à la Task 6.
/// </summary>
public sealed class NextAvailability : Entity, IEstablishmentScoped
{
    private NextAvailability()
    {
    }

    /// <inheritdoc />
    public Guid EstablishmentId { get; private set; }

    /// <summary>Praticien.</summary>
    public Guid ProfessionalId { get; private set; }

    /// <summary>Site.</summary>
    public Guid SiteId { get; private set; }

    /// <summary>Dernière valeur publiée (UTC), ou <see langword="null"/> sans disponibilité.</summary>
    public DateTime? NextAvailableAt { get; private set; }

    /// <summary>Instant de la dernière publication (UTC).</summary>
    public DateTime PublishedAt { get; private set; }

    /// <summary>Enregistre une nouvelle valeur publiée ; renvoie <see langword="false"/> (rien à publier) si elle est identique à la précédente.</summary>
    public bool Publish(DateTime? nextAvailableAt, DateTime publishedAt)
    {
        if (NextAvailableAt == nextAvailableAt)
            return false;

        NextAvailableAt = nextAvailableAt;
        PublishedAt = publishedAt;
        UpdatedAt = DateTime.UtcNow;
        return true;
    }

    /// <summary>Crée l'enregistrement de la valeur publiée.</summary>
    public static NextAvailability Create(Guid establishmentId, Guid professionalId, Guid siteId, DateTime? nextAvailableAt, DateTime publishedAt) => new()
    {
        EstablishmentId = establishmentId,
        ProfessionalId = professionalId,
        SiteId = siteId,
        NextAvailableAt = nextAvailableAt,
        PublishedAt = publishedAt
    };
}
