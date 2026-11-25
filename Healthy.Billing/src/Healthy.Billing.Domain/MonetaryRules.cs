namespace Healthy.Billing.Domain;

/// <summary>
/// Règles monétaires de Billing. Le franc CFA BCEAO (XOF) n'a pas de subdivision (0 décimale, ISO 4217) :
/// un montant XOF ayant des décimales est rejeté, jamais arrondi (D20). Les autres devises gardent les règles actuelles.
/// </summary>
public static class MonetaryRules
{
    /// <summary>Code ISO 4217 de la devise par défaut de Billing.</summary>
    public const string DefaultCurrency = "XOF";

    /// <summary>Message d'erreur de validation d'un montant XOF ayant des décimales.</summary>
    public const string XofDecimalsMessage = "Amount in XOF cannot have decimals.";

    /// <summary>
    /// Indique si le montant respecte la précision de la devise : XOF sans décimale, aucune contrainte pour les autres devises.
    /// </summary>
    public static bool HasValidPrecision(decimal amount, string? currency)
    {
        if (!string.Equals(currency?.Trim(), DefaultCurrency, StringComparison.OrdinalIgnoreCase))
            return true;

        return amount == decimal.Truncate(amount);
    }
}
