using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;

namespace Healthy.Inventory.Application.Commands.DeleteItem;

public sealed record DeleteItemCommand(Guid ItemId) : ICommand<Result>;
