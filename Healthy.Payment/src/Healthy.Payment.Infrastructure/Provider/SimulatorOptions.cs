namespace Healthy.Payment.Infrastructure.Provider;

/// <summary>Réglages du simulateur (<c>Payment:Simulator</c>).</summary>
public sealed class SimulatorOptions
{
    /// <summary>Adresse de la notification (la Gateway) ; vide : aucune notification.</summary>
    public string NotificationUrl { get; set; } = string.Empty;

    /// <summary>Base de la page de paiement simulée (carte).</summary>
    public string CheckoutBaseUrl { get; set; } = "http://localhost:5160/simulator/checkout";

    public int SuccessDelaySeconds { get; set; } = 5;

    public int LateSuccessDelaySeconds { get; set; } = 960;

    public int RefundDelaySeconds { get; set; } = 5;
}
