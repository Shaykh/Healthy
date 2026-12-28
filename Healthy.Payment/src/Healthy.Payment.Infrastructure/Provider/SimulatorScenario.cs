namespace Healthy.Payment.Infrastructure.Provider;

/// <summary>Scénarios du simulateur (D2), choisis par les deux derniers chiffres du numéro payeur ; tout autre numéro, et la carte, réussissent.</summary>
public enum SimulatorScenario
{
    Success = 0,

    /// <summary>Numéro finissant par 01 : refus.</summary>
    Refused = 1,

    /// <summary>02 : aucune réponse, reste en attente.</summary>
    NoResponse = 2,

    /// <summary>03 : succès après la retenue du créneau.</summary>
    LateSuccess = 3,

    /// <summary>04 : paiement réussi, remboursement refusé.</summary>
    RefundRefused = 4,

    /// <summary>05 : réussi mais notification perdue.</summary>
    NotificationLost = 5
}
