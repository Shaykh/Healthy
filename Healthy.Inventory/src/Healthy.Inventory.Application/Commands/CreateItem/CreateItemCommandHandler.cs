using Healthy.Shared.Application.Cqrs;
using Healthy.Inventory.Application.DTOs;
using Healthy.Inventory.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;
using Healthy.Inventory.Domain.Repositories;
using InventoryItemAggregate = Healthy.Inventory.Domain.Aggregates.InventoryItem;
using IUnitOfWork = Healthy.Shared.Application.Common.IUnitOfWork;
using IDomainEventDispatcher = Healthy.Shared.Application.Common.IDomainEventDispatcher;

namespace Healthy.Inventory.Application.Commands.CreateItem;

public sealed class CreateItemCommandHandler(
    IInventoryItemRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateItemCommand, Result<ItemResponse>>
{
    public async Task<Result<ItemResponse>> HandleAsync(CreateItemCommand command, CancellationToken cancellationToken)
    {
        var existsResult = await repository.ExistsByItemCodeAsync(command.ItemCode, null, cancellationToken);
        if (existsResult.IsSuccess && existsResult.Value)
            return Result.Failure<ItemResponse>(Error.Conflict($"Item code {command.ItemCode} already exists."));

        var createResult = InventoryItemAggregate.Create(
            command.ItemCode,
            command.Name,
            command.Description,
            command.Category,
            command.Quantity,
            command.Unit,
            command.MinimumQuantity);

        if (createResult.IsFailure)
            return Result.Failure<ItemResponse>(createResult.Error);

        var item = createResult.Value;
        var addResult = await repository.AddAsync(item, cancellationToken);
        if (addResult.IsFailure)
            return Result.Failure<ItemResponse>(addResult.Error);

        item = addResult.Value;
        await eventDispatcher.DispatchAsync(item.DomainEvents, cancellationToken);
        item.ClearDomainEvents();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(item.ToResponse());
    }
}
