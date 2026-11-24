using Healthy.Shared.Application.Cqrs;
using Healthy.Billing.Application.DTOs;
using Healthy.Billing.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Billing.Domain.Repositories;

namespace Healthy.Billing.Application.Queries.GetInvoiceById;

/// <summary>
/// Handler for getting an invoice by ID.
/// </summary>
public sealed class GetInvoiceByIdQueryHandler(IInvoiceRepository repository) : IQueryHandler<GetInvoiceByIdQuery, Result<InvoiceResponse>>
{
    public async Task<Result<InvoiceResponse>> HandleAsync(GetInvoiceByIdQuery query, CancellationToken cancellationToken)
    {
        var result = await repository.GetByIdAsync(query.InvoiceId, cancellationToken);

        if (result.IsFailure)
            return Result.Failure<InvoiceResponse>(result.Error);

        return Result.Success(result.Value!.ToResponse());
    }
}
