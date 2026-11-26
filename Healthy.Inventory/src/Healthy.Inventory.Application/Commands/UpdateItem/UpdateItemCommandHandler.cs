using Healthy.Inventory.Application.DTOs;
using Healthy.Inventory.Application.Mappings;
using Healthy.Inventory.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;

namespace Healthy.Inventory.Application.Commands.UpdateItem;

public sealed class UpdateItemCommandHandler(
    IInventoryItemRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateItemCommand, Result<ItemResponse>>
{
    public async Task<Result<ItemResponse>> HandleAsync(UpdateItemCommand command, CancellationToken cancellationToken)
    {
        var getResult = await repository.GetByIdAsync(command.ItemId, cancellationToken);
        if (getResult.IsFailure)
            return Result.Failure<ItemResponse>(getResult.Error);

        var item = getResult.Value;
        var updateResult = item.Update(
            command.Name,
            command.Description,
            command.Category,
            command.Quantity,
            command.Unit,
            command.MinimumQuantity);

        if (updateResult.IsFailure)
            return Result.Failure<ItemResponse>(updateResult.Error);

        var saveResult = await repository.UpdateAsync(item, cancellationToken);
        if (saveResult.IsFailure)
            return Result.Failure<ItemResponse>(saveResult.Error);

        await eventDispatcher.DispatchAsync(item.DomainEvents, cancellationToken);
        item.ClearDomainEvents();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(item.ToResponse());
    }
}
