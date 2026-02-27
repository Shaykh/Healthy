using Healthy.Shared.Application.Common;
using Healthy.Billing.Application.DTOs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Billing.Application.Queries.GetInvoiceById;

/// <summary>
/// Query to get an invoice by ID.
/// </summary>
public sealed record GetInvoiceByIdQuery(Guid InvoiceId) : IQuery<Result<InvoiceResponse>>;
