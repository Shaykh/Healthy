using Healthy.Billing.Application.DTOs;
using Healthy.Billing.Domain;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Billing.Application.Commands.CreateInvoice;

/// <summary>
/// Commande de création d'une facture.
/// </summary>
public sealed record CreateInvoiceCommand(
    Guid PatientId,
    InvoiceStatus Status,
    decimal Amount,
    string Currency = "XOF",
    DateOnly? IssueDate = null,
    DateOnly? DueDate = null,
    string? Description = null,
    Guid? AppointmentId = null) : ICommand<Result<InvoiceResponse>>;
