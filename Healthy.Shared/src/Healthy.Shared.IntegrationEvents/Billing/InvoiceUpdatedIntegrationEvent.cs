namespace Healthy.Shared.IntegrationEvents.Billing;

/// <summary>
/// Integration event published when an invoice is updated.
/// </summary>
public sealed record InvoiceUpdatedIntegrationEvent : IntegrationEvent
{
    public Guid InvoiceId { get; init; }
    public Guid PatientId { get; init; }
    public string InvoiceNumber { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public string Currency { get; init; } = string.Empty;
    public DateOnly IssueDate { get; init; }
    public DateOnly? DueDate { get; init; }
    public string? Description { get; init; }
}
