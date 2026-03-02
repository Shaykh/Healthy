using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Pagination;
using Healthy.Inventory.Application.DTOs;
using Healthy.Inventory.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Inventory.Domain.Repositories;

namespace Healthy.Inventory.Application.Queries.GetItems;

public sealed class GetItemsQueryHandler(IInventoryItemRepository repository)
    : IQueryHandler<GetItemsQuery, Result<PagedResult<ItemResponse>>>
{
    public async Task<Result<PagedResult<ItemResponse>>> Handle(GetItemsQuery request, CancellationToken cancellationToken)
    {
        var result = await repository.GetAsync(
            request.Search,
            request.Category,
            request.Page,
            request.PageSize,
            cancellationToken);

        if (result.IsFailure)
            return Result.Failure<PagedResult<ItemResponse>>(result.Error);

        var items = result.Value.ToList();
        var totalResult = await repository.GetTotalCountAsync(request.Search, request.Category, cancellationToken);
        var totalCount = totalResult.IsSuccess ? totalResult.Value : items.Count;

        var itemResponses = items.Select(i => i.ToResponse()).ToList();
        var response = PagedResult<ItemResponse>.Create(itemResponses, request.Page, request.PageSize, totalCount);

        return Result.Success(response);
    }
}
