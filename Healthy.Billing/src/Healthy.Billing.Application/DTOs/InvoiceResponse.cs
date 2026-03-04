using Healthy.Billing.Domain;

namespace Healthy.Billing.Application.DTOs;

/// <summary>
/// Response for invoice information.
/// </summary>
public sealed record InvoiceResponse
{
    public Guid Id { get; init; }
    public Guid PatientId { get; init; }
    public string InvoiceNumber { get; init; } = string.Empty;
    public InvoiceStatus Status { get; init; }
    public decimal Amount { get; init; }
    public string Currency { get; init; } = string.Empty;
    public DateOnly IssueDate { get; init; }
    public DateOnly? DueDate { get; init; }
    public string? Description { get; init; }
    public Guid? AppointmentId { get; init; }
}
