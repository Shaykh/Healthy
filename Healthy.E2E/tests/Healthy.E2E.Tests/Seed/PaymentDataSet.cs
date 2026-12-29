namespace Healthy.E2E.Tests.Seed;

/// <summary>Acte ajouté par le volet paiement, avec sa plage hebdomadaire (tous les jours, pour pouvoir annuler à moins de 24 heures).</summary>
public sealed record SeedPaidAct(int ProfessionalIndex, int EstablishmentIndex, string Label, int FeeXof, int DepositXof);

/// <summary>
/// Volet « paiement » du jeu de recette (itération 17, D19). Toutes les valeurs sont fictives. Le résultat d'un paiement simulé dépend des deux derniers chiffres du
/// numéro payeur (<see cref="OnlinePaymentClient.PayerPhone"/>).
/// </summary>
public static class PaymentDataSet
{
    /// <summary>Scénarios du simulateur : succès, refus, sans réponse, succès tardif, remboursement refusé, notification perdue.</summary>
    public const int Success = 0;
    public const int Refused = 1;
    public const int NoResponse = 2;
    public const int LateSuccess = 3;
    public const int RefundRefused = 4;
    public const int NotificationLost = 5;

    /// <summary>Praticien à acompte (<c>A1</c>) : acte et plage propres, pour ne pas heurter la limite de trois rendez-vous à venir avec le praticien de référence.</summary>
    public static SeedPaidAct DepositAct { get; } = new(5, 5, "Consultation avec acompte (jeu de recette)", 15000, 5000);

    /// <summary>Établissement à pourcentage d'acompte (<c>A2</c>) et praticien qui y exerce.</summary>
    public static SeedBookingTarget Percentage { get; } = new(7, 2, "Consultation de pédiatrie");

    /// <summary>Pourcentage d'acompte posé sur l'établissement <see cref="Percentage"/>.</summary>
    public const int DepositPercent = 30;

    /// <summary>Établissement sans paiement sur place (<c>A3</c>) : le même que celui du volet réservation.</summary>
    public static SeedBookingTarget OnlineOnly { get; } = new(4, 4, "Consultation de gynécologie");

    /// <summary>Paiement réussi du jeu, au nom de la personne à charge, dans l'établissement 1 (lu par <see cref="Billing"/>).</summary>
    public static SeedBookingTarget Paid { get; } = new(1, 1, "Consultation de pédiatrie longue (45 min)");

    /// <summary>Compte de facturation (<c>F</c>) : jamais utilisé par le jeu après son invitation, un TOTP enregistré pendant la campagne ne bloque donc pas le rechargement.</summary>
    public static SeedStaffAccount Billing { get; } = new("billing", "Carine", "Ettien", "establishment_billing");
}
