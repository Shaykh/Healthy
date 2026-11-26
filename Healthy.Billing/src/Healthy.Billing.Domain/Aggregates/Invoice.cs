using Healthy.Billing.Domain.Events;
using Healthy.Shared.Domain.Common;

namespace Healthy.Billing.Domain.Aggregates;

/// <summary>
/// Aggregate root representing an invoice for a patient.
/// </summary>
public sealed class Invoice : AggregateRoot
{
    public Guid PatientId { get; private set; }
    public string InvoiceNumber { get; private set; } = string.Empty;
    public InvoiceStatus Status { get; private set; }
    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = "XOF";
    public DateOnly IssueDate { get; private set; }
    public DateOnly? DueDate { get; private set; }
    public string? Description { get; private set; }
    /// <summary>
    /// When set, this invoice was created for a completed appointment; used to cancel the draft when the appointment is cancelled.
    /// </summary>
    public Guid? AppointmentId { get; private set; }

    private Invoice()
    {
    }

    private Invoice(
        Guid id,
        Guid patientId,
        string invoiceNumber,
        InvoiceStatus status,
        decimal amount,
        string currency,
        DateOnly issueDate,
        DateOnly? dueDate,
        string? description,
        Guid? appointmentId)
    {
        Id = id;
        PatientId = patientId;
        InvoiceNumber = invoiceNumber;
        Status = status;
        Amount = amount;
        Currency = currency;
        IssueDate = issueDate;
        DueDate = dueDate;
        Description = description?.Trim();
        AppointmentId = appointmentId;
    }

    /// <summary>
    /// Creates a new invoice.
    /// </summary>
    /// <param name="appointmentId">Optional. When set, links this invoice to an appointment (e.g. for cancelling the draft when the appointment is cancelled).</param>
    public static Result<Invoice> Create(
        Guid patientId,
        string invoiceNumber,
        InvoiceStatus status,
        decimal amount,
        string currency = "XOF",
        DateOnly? issueDate = null,
        DateOnly? dueDate = null,
        string? description = null,
        Guid? appointmentId = null)
    {
        if (patientId == Guid.Empty)
            return Result.Failure<Invoice>(Error.Validation("Patient ID is required."));

        if (string.IsNullOrWhiteSpace(invoiceNumber))
            return Result.Failure<Invoice>(Error.Validation("Invoice number is required."));

        if (amount < 0)
            return Result.Failure<Invoice>(Error.Validation("Amount cannot be negative."));

        if (string.IsNullOrWhiteSpace(currency))
            return Result.Failure<Invoice>(Error.Validation("Currency is required."));

        if (!MonetaryRules.HasValidPrecision(amount, currency))
            return Result.Failure<Invoice>(Error.Validation(MonetaryRules.XofDecimalsMessage));

        var effectiveIssueDate = issueDate ?? DateOnly.FromDateTime(DateTime.UtcNow);

        var invoice = new Invoice(
            Guid.NewGuid(),
            patientId,
            invoiceNumber.Trim(),
            status,
            amount,
            currency.Trim(),
            effectiveIssueDate,
            dueDate,
            description,
            appointmentId);

        invoice.RaiseDomainEvent(new InvoiceCreatedEvent(
            invoice.Id,
            invoice.PatientId,
            invoice.InvoiceNumber,
            invoice.Status,
            invoice.Amount,
            invoice.Currency,
            invoice.IssueDate,
            invoice.DueDate,
            invoice.Description,
            invoice.AppointmentId));

        return Result.Success(invoice);
    }

    /// <summary>
    /// Updates the invoice.
    /// </summary>
    public Result Update(
        InvoiceStatus status,
        decimal amount,
        string currency,
        DateOnly? dueDate,
        string? description)
    {
        if (amount < 0)
            return Result.Failure(Error.Validation("Amount cannot be negative."));

        if (string.IsNullOrWhiteSpace(currency))
            return Result.Failure(Error.Validation("Currency is required."));

        if (!MonetaryRules.HasValidPrecision(amount, currency))
            return Result.Failure(Error.Validation(MonetaryRules.XofDecimalsMessage));

        Status = status;
        Amount = amount;
        Currency = currency.Trim();
        DueDate = dueDate;
        Description = description?.Trim();

        RaiseDomainEvent(new InvoiceUpdatedEvent(
            Id,
            PatientId,
            InvoiceNumber,
            Status,
            Amount,
            Currency,
            IssueDate,
            DueDate,
            Description));

        return Result.Success();
    }
}
