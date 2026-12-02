using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Billing.Application.Commands.DeleteInvoice;

/// <summary>
/// Commande de suppression (logique) d'une facture.
/// </summary>
public sealed record DeleteInvoiceCommand(Guid InvoiceId) : ICommand<Result>;
