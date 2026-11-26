using Healthy.Inventory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Inventory.Application.Queries.GetItemById;

public sealed record GetItemByIdQuery(Guid ItemId) : IQuery<Result<ItemResponse>>;
