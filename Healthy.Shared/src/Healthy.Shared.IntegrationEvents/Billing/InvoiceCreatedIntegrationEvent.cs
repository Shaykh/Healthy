namespace Healthy.Shared.IntegrationEvents.Billing;

/// <summary>
/// Integration event published when an invoice is created.
/// </summary>
public sealed record InvoiceCreatedIntegrationEvent : IntegrationEvent
{
    public Guid InvoiceId { get; init; }
    public Guid PatientId { get; init; }
    public string InvoiceNumber { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty; // Draft, Issued, Paid, Cancelled
    public decimal Amount { get; init; }
    public string Currency { get; init; } = string.Empty;
    public DateOnly IssueDate { get; init; }
    public DateOnly? DueDate { get; init; }
    public string? Description { get; init; }
}
