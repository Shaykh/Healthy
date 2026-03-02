using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Pagination;
using Healthy.Billing.Application.DTOs;
using Healthy.Billing.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Billing.Domain.Repositories;

namespace Healthy.Billing.Application.Queries.GetInvoices;

/// <summary>
/// Handler for getting a list of invoices.
/// </summary>
public sealed class GetInvoicesQueryHandler(IInvoiceRepository repository) : IQueryHandler<GetInvoicesQuery, Result<PagedResult<InvoiceResponse>>>
{
    public async Task<Result<PagedResult<InvoiceResponse>>> Handle(GetInvoicesQuery request, CancellationToken cancellationToken)
    {
        var result = await repository.GetAsync(request.PatientId, request.Status, request.Page, request.PageSize, cancellationToken);

        if (result.IsFailure)
            return Result.Failure<PagedResult<InvoiceResponse>>(result.Error);

        var invoiceList = result.Value.ToList();
        var totalResult = await repository.GetTotalCountAsync(request.PatientId, request.Status, cancellationToken);
        var totalCount = totalResult.IsSuccess ? totalResult.Value : invoiceList.Count;

        var items = invoiceList.Select(i => i.ToResponse()).ToList();
        var response = PagedResult<InvoiceResponse>.Create(items, request.Page, request.PageSize, totalCount);

        return Result.Success(response);
    }
}
