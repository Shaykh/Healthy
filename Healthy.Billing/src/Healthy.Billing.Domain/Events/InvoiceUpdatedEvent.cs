using Healthy.Shared.Domain.Events;
using InvoiceStatus = Healthy.Billing.Domain.InvoiceStatus;

namespace Healthy.Billing.Domain.Events;

/// <summary>
/// Événement de domaine levé à la mise à jour d'une facture.
/// </summary>
public sealed record InvoiceUpdatedEvent(
    Guid InvoiceId,
    Guid PatientId,
    string InvoiceNumber,
    InvoiceStatus Status,
    decimal Amount,
    string Currency,
    DateOnly IssueDate,
    DateOnly? DueDate,
    string? Description) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
