using Healthy.Billing.Application.DTOs;
using Healthy.Billing.Application.Mappings;
using Healthy.Billing.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;

namespace Healthy.Billing.Application.Queries.GetInvoices;

/// <summary>
/// Handler de la requête d'obtention d'une liste de factures.
/// </summary>
public sealed class GetInvoicesQueryHandler(IInvoiceRepository repository) : IQueryHandler<GetInvoicesQuery, Result<PagedResult<InvoiceResponse>>>
{
    public async Task<Result<PagedResult<InvoiceResponse>>> HandleAsync(GetInvoicesQuery query, CancellationToken cancellationToken)
    {
        var result = await repository.GetAsync(query.PatientId, query.Status, query.Page, query.PageSize, cancellationToken);

        if (result.IsFailure)
            return Result.Failure<PagedResult<InvoiceResponse>>(result.Error);

        var invoiceList = result.Value.ToList();
        var totalResult = await repository.GetTotalCountAsync(query.PatientId, query.Status, cancellationToken);
        var totalCount = totalResult.IsSuccess ? totalResult.Value : invoiceList.Count;

        var items = invoiceList.Select(i => i.ToResponse()).ToList();
        var response = PagedResult<InvoiceResponse>.Create(items, query.Page, query.PageSize, totalCount);

        return Result.Success(response);
    }
}
