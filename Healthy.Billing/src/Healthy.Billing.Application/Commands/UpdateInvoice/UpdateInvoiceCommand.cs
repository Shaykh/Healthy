using Healthy.Shared.Application.Common;
using Healthy.Billing.Application.DTOs;
using Healthy.Billing.Domain;
using Healthy.Shared.Domain.Common;

namespace Healthy.Billing.Application.Commands.UpdateInvoice;

/// <summary>
/// Command to update an existing invoice.
/// </summary>
public sealed record UpdateInvoiceCommand(
    Guid InvoiceId,
    InvoiceStatus Status,
    decimal Amount,
    string Currency = "USD",
    DateOnly? DueDate = null,
    string? Description = null) : ICommand<Result<InvoiceResponse>>;
