using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Pagination;
using Healthy.Inventory.Application.DTOs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Inventory.Application.Queries.GetItems;

public sealed record GetItemsQuery(
    string? Search = null,
    string? Category = null,
    int Page = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<ItemResponse>>>;
