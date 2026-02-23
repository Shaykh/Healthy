using Healthy.Shared.Application.Common;
using Healthy.Inventory.Application.DTOs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Inventory.Application.Commands.CreateItem;

public sealed record CreateItemCommand(
    string ItemCode,
    string Name,
    string? Description,
    string Category,
    decimal Quantity,
    string Unit,
    decimal MinimumQuantity) : ICommand<Result<ItemResponse>>;
