using Healthy.Billing.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Billing.Application.Queries.GetInvoiceById;

/// <summary>
/// Requête d'obtention d'une facture par son identifiant.
/// </summary>
public sealed record GetInvoiceByIdQuery(Guid InvoiceId) : IQuery<Result<InvoiceResponse>>;
