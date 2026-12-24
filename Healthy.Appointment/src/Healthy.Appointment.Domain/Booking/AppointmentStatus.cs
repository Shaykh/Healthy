namespace Healthy.Appointment.Domain.Booking;

/// <summary>Statut d'un rendez-vous (spécifications § 3). À l'itération 16, seuls <see cref="Confirmed"/> et <see cref="Cancelled"/> sont produits ; les autres arrivent avec le paiement (17) et l'accueil (18).</summary>
public enum AppointmentStatus
{
    /// <summary>Réservé, paiement en ligne attendu (itération 17).</summary>
    PendingPayment,

    /// <summary>Confirmation manuelle par l'établissement, non utilisée au MVP.</summary>
    Pending,

    /// <summary>Confirmé (paiement sur place ou payé).</summary>
    Confirmed,

    /// <summary>Patient arrivé à l'accueil (itération 18).</summary>
    Arrived,

    /// <summary>Consultation commencée (itération 18).</summary>
    InConsultation,

    /// <summary>Terminé (itération 18).</summary>
    Completed,

    /// <summary>Annulé par le patient ou l'établissement.</summary>
    Cancelled,

    /// <summary>Patient absent (itération 18).</summary>
    NoShow,

    /// <summary>Retenue de paiement échue (itération 17).</summary>
    Expired
}

/// <summary>Mode de paiement d'un rendez-vous (noms du contrat).</summary>
public static class AppointmentPaymentMode
{
    /// <summary>Paiement en ligne (itération 17).</summary>
    public const string Online = "online";

    /// <summary>Paiement sur place.</summary>
    public const string OnSite = "on_site";
}

/// <summary>Type de rendez-vous (noms du contrat).</summary>
public static class AppointmentKind
{
    /// <summary>Première consultation (valeur par défaut).</summary>
    public const string First = "first";

    /// <summary>Suivi.</summary>
    public const string FollowUp = "follow_up";

    /// <summary>Contrôle.</summary>
    public const string Check = "check";

    /// <summary>Urgence non vitale.</summary>
    public const string NonVitalEmergency = "non_vital_emergency";

    /// <summary>Valeurs admises.</summary>
    public static readonly IReadOnlyList<string> All = [First, FollowUp, Check, NonVitalEmergency];
}

/// <summary>Auteur d'une annulation (noms du contrat).</summary>
public static class AppointmentCancelledBy
{
    /// <summary>Le patient ou son responsable.</summary>
    public const string Patient = "patient";

    /// <summary>L'établissement (professionnel, suspension).</summary>
    public const string Establishment = "establishment";
}
