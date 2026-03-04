using Healthy.Shared.Application.Common;
using Healthy.Billing.Application.DTOs;
using Healthy.Billing.Domain;
using Healthy.Shared.Domain.Common;

namespace Healthy.Billing.Application.Commands.CreateInvoice;

/// <summary>
/// Command to create a new invoice.
/// </summary>
public sealed record CreateInvoiceCommand(
    Guid PatientId,
    InvoiceStatus Status,
    decimal Amount,
    string Currency = "USD",
    DateOnly? IssueDate = null,
    DateOnly? DueDate = null,
    string? Description = null,
    Guid? AppointmentId = null) : ICommand<Result<InvoiceResponse>>;
