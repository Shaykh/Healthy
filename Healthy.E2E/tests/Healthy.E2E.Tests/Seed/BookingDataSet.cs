namespace Healthy.E2E.Tests.Seed;

/// <summary>Patient fictif du volet réservation : connexion par code SMS (simulateur de Keycloak).</summary>
public sealed record SeedPatient(string Phone, string FirstName, string LastName, string DateOfBirth, string Gender);

/// <summary>Praticien, établissement et acte visés par un scénario du volet réservation.</summary>
public sealed record SeedBookingTarget(int ProfessionalIndex, int EstablishmentIndex, string ActLabel);

/// <summary>
/// Volet « réservation » du jeu de recette (itération 16, D18). Toutes les valeurs sont fictives. Les scénarios sont choisis pour ne pas modifier ceux du volet
/// agenda (<see cref="RecetteDataSet"/>).
/// </summary>
public static class BookingDataSet
{
    /// <summary>Patiente P1 : porte les rendez-vous et la personne à charge.</summary>
    public static SeedPatient Patient { get; } = new("+2250700000001", "Aya", "Kouassi", "1988-04-12", "female");

    /// <summary>Patient P2 : inscrit en liste d'attente, non responsable de la personne à charge de P1.</summary>
    public static SeedPatient WaitlistPatient { get; } = new("+2250700000002", "Moussa", "Ouedraogo", "1979-09-30", "male");

    /// <summary>Personne à charge de P1 (enfant).</summary>
    public static SeedPatient Dependent { get; } = new(string.Empty, "Emma", "Kouassi", "2018-03-04", "female");

    /// <summary>Praticien de référence (<c>seed.pro01</c>) : rendez-vous futurs de P1 et liste d'attente de P2.</summary>
    public static SeedBookingTarget Reference { get; } = new(1, 1, "Consultation de pédiatrie");

    /// <summary>Nombre de rendez-vous futurs de P1 avec le praticien de référence (le maximum, RG-035).</summary>
    public const int FutureAppointments = 3;

    /// <summary>
    /// Rendez-vous passé : praticien sans plage permanente ; acte court, plage temporaire et délai minimal nul le temps de la réservation, puis attente du début.
    /// </summary>
    public static SeedBookingTarget Past { get; } = new(9, 5, "Contrôle rapide (jeu de recette)");

    /// <summary>Durée de l'acte du rendez-vous passé (le minimum d'un acte) : borne l'attente.</summary>
    public const int PastActDurationMinutes = 5;

    /// <summary>Plage de l'établissement <b>sans paiement sur place</b> : réservable en ligne seulement depuis l'itération 17 (aucun créneau si le paiement en ligne est désactivé).</summary>
    public static SeedRule NoOnSitePaymentRule { get; } = new(4, 4, 5, "08:00", "12:00", true, ["Consultation de gynécologie"]);

    /// <summary>Praticien vérifié dont la fiche n'est pas publiée (son seul établissement reste en brouillon), hors des douze praticiens publiés.</summary>
    public static SeedProfessional UnpublishedProfessional { get; } = new(13, "Akissi", "Nguessan", "female", "medecine-generale");

    /// <summary>Établissement en brouillon de ce praticien.</summary>
    public const string UnpublishedEstablishmentName = "Cabinet non publié (jeu de recette)";

    /// <summary>Acte de ce praticien.</summary>
    public const string UnpublishedActLabel = "Consultation de médecine générale";
}
