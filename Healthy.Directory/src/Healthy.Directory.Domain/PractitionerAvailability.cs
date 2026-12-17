namespace Healthy.Directory.Domain;

/// <summary>
/// Prochaine disponibilité d'un praticien sur un site, projection de <c>appointment.slots-changed</c> (itération 14, D1). Nulle quand plus aucune disponibilité n'est
/// ouverte. Table publique hors RLS (identifiants et une date).
/// </summary>
public sealed class PractitionerAvailability
{
    private PractitionerAvailability()
    {
    }

    /// <summary>Identifiant du professionnel.</summary>
    public Guid ProfessionalId { get; private set; }

    /// <summary>Identifiant du site.</summary>
    public Guid SiteId { get; private set; }

    /// <summary>Prochaine disponibilité, ou <see langword="null"/>.</summary>
    public DateTime? NextAvailableAt { get; private set; }

    /// <summary>Instant (UTC) de l'événement qui a produit l'état courant.</summary>
    public DateTime UpdatedAt { get; private set; }

    /// <summary>Crée la disponibilité d'un praticien sur un site.</summary>
    public static PractitionerAvailability Create(Guid professionalId, Guid siteId, DateTime? nextAvailableAt, DateTime occurredAt) =>
        new() { ProfessionalId = professionalId, SiteId = siteId, NextAvailableAt = nextAvailableAt, UpdatedAt = occurredAt };

    /// <summary>Applique un nouvel état ; un événement plus ancien est ignoré.</summary>
    /// <returns><see langword="true"/> si l'état a été appliqué.</returns>
    public bool Apply(DateTime? nextAvailableAt, DateTime occurredAt)
    {
        if (occurredAt < UpdatedAt)
            return false;

        NextAvailableAt = nextAvailableAt;
        UpdatedAt = occurredAt;
        return true;
    }
}
