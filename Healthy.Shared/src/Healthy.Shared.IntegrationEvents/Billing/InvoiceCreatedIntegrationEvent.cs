namespace Healthy.Shared.IntegrationEvents.Billing;

/// <summary>
/// Événement d'intégration publié lorsqu'une facture est créée.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record InvoiceCreatedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant de la facture.</summary>
    public Guid InvoiceId { get; init; }
    /// <summary>Identifiant du patient.</summary>
    public Guid PatientId { get; init; }
    /// <summary>Numéro de la facture.</summary>
    public string InvoiceNumber { get; init; } = string.Empty;
    /// <summary>Statut de la facture : <c>Draft</c>, <c>Issued</c>, <c>Paid</c> ou <c>Cancelled</c>.</summary>
    public string Status { get; init; } = string.Empty; // Draft, Issued, Paid, Cancelled
    /// <summary>Montant de la facture.</summary>
    public decimal Amount { get; init; }
    /// <summary>Devise du montant.</summary>
    public string Currency { get; init; } = string.Empty;
    /// <summary>Date d'émission de la facture.</summary>
    public DateOnly IssueDate { get; init; }
    /// <summary>Date d'échéance, ou <see langword="null"/> si la facture n'en a pas.</summary>
    public DateOnly? DueDate { get; init; }
    /// <summary>Description de la facture, facultative.</summary>
    public string? Description { get; init; }
}
