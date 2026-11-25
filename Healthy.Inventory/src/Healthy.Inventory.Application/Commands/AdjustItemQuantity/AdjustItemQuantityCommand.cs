using Healthy.Shared.Application.Cqrs;
using Healthy.Inventory.Application.DTOs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Inventory.Application.Commands.AdjustItemQuantity;

public sealed record AdjustItemQuantityCommand(Guid ItemId, decimal QuantityDelta) : ICommand<Result<ItemResponse>>;
