using Healthy.Shared.Application.Common;
using Healthy.Inventory.Application.DTOs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Inventory.Application.Commands.UpdateItem;

public sealed record UpdateItemCommand(
    Guid ItemId,
    string Name,
    string? Description,
    string Category,
    decimal Quantity,
    string Unit,
    decimal MinimumQuantity) : ICommand<Result<ItemResponse>>;
