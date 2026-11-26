using Healthy.Billing.Domain;

namespace Healthy.Billing.Application.DTOs;

/// <summary>
/// Request for creating a new invoice.
/// </summary>
public sealed record CreateInvoiceRequest
{
    public Guid PatientId { get; init; }
    public InvoiceStatus Status { get; init; }
    public decimal Amount { get; init; }
    public string Currency { get; init; } = "XOF";
    public DateOnly? IssueDate { get; init; }
    public DateOnly? DueDate { get; init; }
    public string? Description { get; init; }
}
