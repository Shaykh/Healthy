namespace Healthy.Billing.Domain;

/// <summary>
/// Statut d'une facture dans le cycle de vie de la facturation.
/// </summary>
public enum InvoiceStatus
{
    Draft = 0,
    Issued = 1,
    Paid = 2,
    Cancelled = 3
}
