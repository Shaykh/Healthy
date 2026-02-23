using Healthy.Shared.Application.Common;
using Healthy.Inventory.Application.DTOs;
using Healthy.Inventory.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Inventory.Domain.Repositories;

namespace Healthy.Inventory.Application.Queries.GetItems;

public sealed class GetItemsQueryHandler(IInventoryItemRepository repository)
    : IQueryHandler<GetItemsQuery, Result<ItemListResponse>>
{
    public async Task<Result<ItemListResponse>> Handle(GetItemsQuery request, CancellationToken cancellationToken)
    {
        var result = await repository.GetAsync(
            request.Search,
            request.Category,
            request.Page,
            request.PageSize,
            cancellationToken);

        if (result.IsFailure)
            return Result.Failure<ItemListResponse>(result.Error);

        var items = result.Value.ToList();
        var totalResult = await repository.GetTotalCountAsync(request.Search, request.Category, cancellationToken);
        var totalCount = totalResult.IsSuccess ? totalResult.Value : items.Count;

        var response = new ItemListResponse
        {
            Items = items.Select(i => i.ToResponse()).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };

        return Result.Success(response);
    }
}
