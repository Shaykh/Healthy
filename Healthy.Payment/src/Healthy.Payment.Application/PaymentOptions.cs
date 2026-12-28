namespace Healthy.Payment.Application;

/// <summary>Réglages applicatifs (section <c>Payment</c>).</summary>
public sealed class PaymentOptions
{
    /// <summary>Hôtes admis d'une page de paiement de l'agrégateur (D13).</summary>
    public string[] AllowedRedirectHosts { get; set; } = [];
}
