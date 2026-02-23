using Healthy.Shared.Application.Common;
using Healthy.Inventory.Application.DTOs;
using Healthy.Inventory.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Inventory.Domain.Repositories;

namespace Healthy.Inventory.Application.Queries.GetItemById;

public sealed class GetItemByIdQueryHandler(IInventoryItemRepository repository)
    : IQueryHandler<GetItemByIdQuery, Result<ItemResponse>>
{
    public async Task<Result<ItemResponse>> Handle(GetItemByIdQuery request, CancellationToken cancellationToken)
    {
        var result = await repository.GetByIdAsync(request.ItemId, cancellationToken);
        if (result.IsFailure)
            return Result.Failure<ItemResponse>(result.Error);

        return Result.Success(result.Value.ToResponse());
    }
}
