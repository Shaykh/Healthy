using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Pagination;
using Healthy.Billing.Application.DTOs;
using Healthy.Billing.Domain;
using Healthy.Shared.Domain.Common;

namespace Healthy.Billing.Application.Queries.GetInvoices;

/// <summary>
/// Query to get a paginated list of invoices with optional filters.
/// </summary>
public sealed record GetInvoicesQuery(
    Guid? PatientId = null,
    InvoiceStatus? Status = null,
    int Page = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<InvoiceResponse>>>;
