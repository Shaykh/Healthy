using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Domain.Entities;

/// <summary>
/// Projection de <c>staff.professional-registered</c> (D8) : coordonnées d'un professionnel pour l'envoi d'e-mails. L'identifiant est celui du professionnel.
/// Table transverse (un professionnel n'appartient pas à un établissement) : ni <c>IEstablishmentScoped</c> ni RLS. L'adresse n'est jamais journalisée en clair.
/// </summary>
public sealed class ProfessionalContact : Entity
{
    private ProfessionalContact()
    {
    }

    private ProfessionalContact(Guid professionalId) : base(professionalId)
    {
    }

    /// <summary>Adresse e-mail du professionnel.</summary>
    public string Email { get; private set; } = string.Empty;

    /// <summary>Prénom.</summary>
    public string FirstName { get; private set; } = string.Empty;

    /// <summary>Nom.</summary>
    public string LastName { get; private set; } = string.Empty;

    /// <summary>Date (UTC) de l'événement qui a produit l'état courant : un événement plus ancien reçu en retard est ignoré.</summary>
    public DateTime LastEventAt { get; private set; }

    /// <summary>Crée la projection des coordonnées d'un professionnel.</summary>
    public static ProfessionalContact Create(Guid professionalId, string email, string firstName, string lastName, DateTime occurredAt) => new(professionalId)
    {
        Email = email.Trim(),
        FirstName = firstName.Trim(),
        LastName = lastName.Trim(),
        LastEventAt = occurredAt
    };

    /// <summary>Applique de nouvelles coordonnées ; un événement plus ancien que l'état courant est ignoré (livraison dans le désordre).</summary>
    /// <returns><see langword="true"/> si l'état a été appliqué.</returns>
    public bool Apply(string email, string firstName, string lastName, DateTime occurredAt)
    {
        if (occurredAt < LastEventAt)
            return false;

        Email = email.Trim();
        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        LastEventAt = occurredAt;
        UpdatedAt = DateTime.UtcNow;
        return true;
    }
}
