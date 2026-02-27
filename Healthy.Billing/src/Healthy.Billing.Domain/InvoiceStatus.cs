namespace Healthy.Billing.Domain;

/// <summary>
/// Status of an invoice in the billing lifecycle.
/// </summary>
public enum InvoiceStatus
{
    Draft = 0,
    Issued = 1,
    Paid = 2,
    Cancelled = 3
}
