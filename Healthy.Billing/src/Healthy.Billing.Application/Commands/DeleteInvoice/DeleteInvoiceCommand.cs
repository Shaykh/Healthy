using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Billing.Application.Commands.DeleteInvoice;

/// <summary>
/// Command to delete an invoice (soft delete).
/// </summary>
public sealed record DeleteInvoiceCommand(Guid InvoiceId) : ICommand<Result>;
