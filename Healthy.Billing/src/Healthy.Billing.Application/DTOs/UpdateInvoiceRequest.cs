using Healthy.Billing.Domain;

namespace Healthy.Billing.Application.DTOs;

/// <summary>
/// Requête de mise à jour d'une facture.
/// </summary>
public sealed record UpdateInvoiceRequest
{
    public InvoiceStatus Status { get; init; }
    public decimal Amount { get; init; }
    public string Currency { get; init; } = "XOF";
    public DateOnly? DueDate { get; init; }
    public string? Description { get; init; }
}
