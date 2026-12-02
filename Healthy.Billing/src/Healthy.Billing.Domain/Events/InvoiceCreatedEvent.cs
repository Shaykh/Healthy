using Healthy.Shared.Domain.Events;
using InvoiceStatus = Healthy.Billing.Domain.InvoiceStatus;

namespace Healthy.Billing.Domain.Events;

/// <summary>
/// Événement de domaine levé à la création d'une facture.
/// </summary>
public sealed record InvoiceCreatedEvent(
    Guid InvoiceId,
    Guid PatientId,
    string InvoiceNumber,
    InvoiceStatus Status,
    decimal Amount,
    string Currency,
    DateOnly IssueDate,
    DateOnly? DueDate,
    string? Description,
    Guid? AppointmentId = null) : IDomainEvent
{
    public DateTime OccurredOn { get; } = DateTime.UtcNow;
}
