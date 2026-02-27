using Healthy.Shared.Application.Common;
using Healthy.Billing.Application.DTOs;
using Healthy.Billing.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Billing.Domain.Repositories;

namespace Healthy.Billing.Application.Queries.GetInvoices;

/// <summary>
/// Handler for getting a list of invoices.
/// </summary>
public sealed class GetInvoicesQueryHandler(IInvoiceRepository repository) : IQueryHandler<GetInvoicesQuery, Result<InvoiceListResponse>>
{
    public async Task<Result<InvoiceListResponse>> Handle(GetInvoicesQuery request, CancellationToken cancellationToken)
    {
        var result = await repository.GetAsync(request.PatientId, request.Status, request.Page, request.PageSize, cancellationToken);

        if (result.IsFailure)
            return Result.Failure<InvoiceListResponse>(result.Error);

        var invoiceList = result.Value.ToList();
        var totalResult = await repository.GetTotalCountAsync(request.PatientId, request.Status, cancellationToken);
        var totalCount = totalResult.IsSuccess ? totalResult.Value : invoiceList.Count;

        var response = new InvoiceListResponse
        {
            Items = invoiceList.Select(i => i.ToResponse()).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };

        return Result.Success(response);
    }
}
