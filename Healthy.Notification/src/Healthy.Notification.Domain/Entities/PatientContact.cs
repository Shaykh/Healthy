using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Domain.Entities;

/// <summary>
/// Projection de <c>patient.registered</c> et <c>patient.phone-changed</c> (D8) : numéro de téléphone d'un patient pour l'envoi de SMS. L'identifiant est celui du patient.
/// Table transverse (un patient n'appartient pas à un établissement) : ni <c>IEstablishmentScoped</c> ni RLS. Le numéro n'est jamais journalisé en clair ; à <c>patient.account-deleted</c>
/// la ligne n'est pas supprimée mais <b>purgée</b> (pierre tombale : numéro effacé, <c>DeletedAt</c> renseigné), pour qu'un événement de contact livré en retard ne
/// recrée pas le contact d'un compte supprimé (REV-13-003).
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

    /// <summary>Indique que le contact est purgé (pierre tombale) : il ne porte plus de numéro et ignore tout événement ultérieur.</summary>
    public bool IsPurged => DeletedAt is not null;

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
        if (IsPurged || occurredAt < LastEventAt)
            return false;

        Phone = phone.Trim();
        LastEventAt = occurredAt;
        UpdatedAt = DateTime.UtcNow;
        return true;
    }

    /// <summary>Purge le contact (<c>patient.account-deleted</c>) : efface le numéro et garde la ligne comme pierre tombale. Sans effet si déjà purgé.</summary>
    public void Purge()
    {
        if (IsPurged)
            return;

        Phone = string.Empty;
        Delete();
    }
}
