namespace Healthy.Appointment.Domain.Booking;

/// <summary>
/// Projection du champ <c>MissingFields</c> des événements de Patient (US-003 c1, RG-005) : noms des champs manquants pour réserver, <b>jamais de valeur</b>. Aucune ligne ou
/// <see cref="MissingFields"/> nul : profil inconnu, donc incomplet. <see cref="Erased"/> est la pierre tombale posée à <c>patient.account-deleted</c> : tout message ultérieur sur ce
/// patient est ignoré. Identifiants et noms de champs seulement, <b>hors RLS</b>, exception figée par un test d'architecture.
/// </summary>
public sealed class BookingProfile
{
    /// <summary>Patient (titulaire ou personne à charge).</summary>
    public Guid PatientId { get; set; }

    /// <summary>Noms des champs manquants ; liste vide : profil complet.</summary>
    public List<string>? MissingFields { get; set; }

    /// <summary>Compte supprimé : la ligne n'est plus alimentée.</summary>
    public bool Erased { get; set; }

    /// <summary>Date (UTC) du dernier événement appliqué : un événement plus ancien est ignoré.</summary>
    public DateTime LastEventAt { get; set; }

    /// <summary>Efface l'état et pose la pierre tombale.</summary>
    public void Erase(DateTime now)
    {
        MissingFields = null;
        Erased = true;
        LastEventAt = now;
    }
}
