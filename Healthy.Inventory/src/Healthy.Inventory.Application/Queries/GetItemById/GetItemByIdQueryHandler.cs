using Healthy.Shared.Application.Cqrs;
using Healthy.Inventory.Application.DTOs;
using Healthy.Inventory.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Inventory.Domain.Repositories;

namespace Healthy.Inventory.Application.Queries.GetItemById;

public sealed class GetItemByIdQueryHandler(IInventoryItemRepository repository)
    : IQueryHandler<GetItemByIdQuery, Result<ItemResponse>>
{
    public async Task<Result<ItemResponse>> HandleAsync(GetItemByIdQuery query, CancellationToken cancellationToken)
    {
        var result = await repository.GetByIdAsync(query.ItemId, cancellationToken);
        if (result.IsFailure)
            return Result.Failure<ItemResponse>(result.Error);

        return Result.Success(result.Value.ToResponse());
    }
}
