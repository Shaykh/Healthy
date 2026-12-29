namespace Healthy.Appointment.Application.Booking;

/// <summary>Motifs fermés de la portée système du service Appointment (liste figée par un test d'architecture).</summary>
public enum AppointmentSystemReason
{
    /// <summary>Libération d'un créneau (annulation, déplacement) : lecture de la liste d'attente de tous les patients et création de l'offre.</summary>
    WaitlistSlotRelease,

    /// <summary>Tâche périodique des offres de liste d'attente : offres échues, offre suivante.</summary>
    WaitlistOfferTask,

    /// <summary>Suspension d'un praticien (D10) : retrouve, tous établissements confondus, ceux où il a des rendez-vous à venir actifs, pour les annuler dans chacun.</summary>
    ProfessionalSuspension,

    /// <summary>
    /// Suppression définitive d'un compte patient (REV-16-009) : retrouve les rendez-vous du compte dans tous les établissements et ferme ses inscriptions et offres. L'événement ne porte
    /// ni établissement ni patient connecté : aucune autre portée ne permet de les lire.
    /// </summary>
    AccountDeletion,

    /// <summary>Expiration des retenues de paiement (itération 17, D4) : retrouve les rendez-vous échus de tous les établissements et sert la liste d'attente.</summary>
    PaymentHoldExpiry,

    /// <summary>
    /// Résultat d'un paiement (itération 17, D9) : l'événement n'a aucun patient connecté ; la limite de 3 rendez-vous et le chevauchement d'un patient (RG-035) se relisent tous établissements confondus.
    /// </summary>
    PaymentResult
}

/// <summary>
/// Portée système nommée (D12, V13) : ouvre, pour la durée du bloc, l'accès aux tables de liste d'attente au-delà du patient actif (<c>app.appointment_system</c>), pour un motif fermé.
/// À ouvrir <b>avant</b> toute ouverture de connexion du bloc (l'intercepteur lit la portée à l'ouverture).
/// </summary>
public interface IAppointmentSystemAccess
{
    /// <summary>Ouvre la portée ; la libération du résultat la ferme.</summary>
    IDisposable Begin(AppointmentSystemReason reason);
}
