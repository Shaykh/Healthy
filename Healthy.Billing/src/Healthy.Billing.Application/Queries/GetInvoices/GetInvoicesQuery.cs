using Healthy.Billing.Application.DTOs;
using Healthy.Billing.Domain;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;

namespace Healthy.Billing.Application.Queries.GetInvoices;

/// <summary>
/// Requête d'obtention d'une liste paginée de factures, avec des filtres facultatifs.
/// </summary>
public sealed record GetInvoicesQuery(
    Guid? PatientId = null,
    InvoiceStatus? Status = null,
    int Page = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<InvoiceResponse>>>;
