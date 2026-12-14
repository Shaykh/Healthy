using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Domain.Entities;

/// <summary>
/// Projection de <c>patient.registered</c> et <c>patient.phone-changed</c> (D8) : numéro de téléphone d'un patient pour l'envoi de SMS. L'identifiant est celui du patient.
/// Table transverse (un patient n'appartient pas à un établissement) : ni <c>IEstablishmentScoped</c> ni RLS. Le numéro n'est jamais journalisé en clair ; la ligne est
/// supprimée à <c>patient.account-deleted</c>.
/// </summary>
public sealed class PatientContact : Entity
{
    private PatientContact()
    {
    }

    private PatientContact(Guid patientId) : base(patientId)
    {
    }

    /// <summary>Numéro de téléphone au format E.164.</summary>
    public string Phone { get; private set; } = string.Empty;

    /// <summary>Date (UTC) de l'événement qui a produit l'état courant : un événement plus ancien reçu en retard est ignoré.</summary>
    public DateTime LastEventAt { get; private set; }

    /// <summary>Crée la projection du téléphone d'un patient.</summary>
    public static PatientContact Create(Guid patientId, string phone, DateTime occurredAt) => new(patientId)
    {
        Phone = phone.Trim(),
        LastEventAt = occurredAt
    };

    /// <summary>Applique un nouveau numéro ; un événement plus ancien que l'état courant est ignoré (livraison dans le désordre).</summary>
    /// <returns><see langword="true"/> si l'état a été appliqué.</returns>
    public bool Apply(string phone, DateTime occurredAt)
    {
        if (occurredAt < LastEventAt)
            return false;

        Phone = phone.Trim();
        LastEventAt = occurredAt;
        UpdatedAt = DateTime.UtcNow;
        return true;
    }
}
