using Healthy.Billing.Domain.Events;
using Healthy.Shared.Domain.Common;

namespace Healthy.Billing.Domain.Aggregates;

/// <summary>
/// Racine d'agrégat représentant la facture d'un patient.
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
    /// Si elle est renseignée, la facture a été créée pour un rendez-vous terminé ; sert à annuler le brouillon lorsque le rendez-vous est annulé.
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
    /// Crée une facture.
    /// </summary>
    /// <param name="patientId">Identifiant du patient facturé ; ne doit pas être vide.</param>
    /// <param name="invoiceNumber">Numéro de la facture ; obligatoire.</param>
    /// <param name="status">Statut initial de la facture.</param>
    /// <param name="amount">Montant de la facture ; ne peut pas être négatif et doit respecter la précision de la devise (XOF sans décimale).</param>
    /// <param name="currency">Code de la devise ; XOF par défaut.</param>
    /// <param name="issueDate">Date d'émission ; la date du jour (UTC) par défaut.</param>
    /// <param name="dueDate">Date d'échéance (facultative).</param>
    /// <param name="description">Description de la facture (facultative).</param>
    /// <param name="appointmentId">Facultatif. S'il est renseigné, lie la facture à un rendez-vous (par exemple pour annuler le brouillon lorsque le rendez-vous est annulé).</param>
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
    /// Met à jour la facture.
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
