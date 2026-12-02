using Healthy.Billing.Application.DTOs;
using Healthy.Billing.Application.Mappings;
using Healthy.Billing.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Billing.Application.Queries.GetInvoiceById;

/// <summary>
/// Handler de la requête d'obtention d'une facture par son identifiant.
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
