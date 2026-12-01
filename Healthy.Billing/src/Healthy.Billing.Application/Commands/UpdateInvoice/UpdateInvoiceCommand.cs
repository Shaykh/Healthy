using Healthy.Billing.Application.DTOs;
using Healthy.Billing.Domain;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Billing.Application.Commands.UpdateInvoice;

/// <summary>
/// Commande de mise à jour d'une facture existante.
/// </summary>
public sealed record UpdateInvoiceCommand(
    Guid InvoiceId,
    InvoiceStatus Status,
    decimal Amount,
    string Currency = "XOF",
    DateOnly? DueDate = null,
    string? Description = null) : ICommand<Result<InvoiceResponse>>;
