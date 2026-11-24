using Healthy.Shared.Application.Cqrs;
using Healthy.Inventory.Application.DTOs;
using Healthy.Inventory.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Inventory.Domain.Repositories;
using IUnitOfWork = Healthy.Shared.Application.Common.IUnitOfWork;

namespace Healthy.Inventory.Application.Commands.AdjustItemQuantity;

public sealed class AdjustItemQuantityCommandHandler(IInventoryItemRepository repository, IUnitOfWork unitOfWork)
    : ICommandHandler<AdjustItemQuantityCommand, Result<ItemResponse>>
{
    public async Task<Result<ItemResponse>> HandleAsync(AdjustItemQuantityCommand command, CancellationToken cancellationToken)
    {
        var getResult = await repository.GetByIdAsync(command.ItemId, cancellationToken);
        if (getResult.IsFailure)
            return Result.Failure<ItemResponse>(getResult.Error);

        var item = getResult.Value;
        var adjustResult = item.AdjustQuantity(command.QuantityDelta);
        if (adjustResult.IsFailure)
            return Result.Failure<ItemResponse>(adjustResult.Error);

        var saveResult = await repository.UpdateAsync(item, cancellationToken);
        if (saveResult.IsFailure)
            return Result.Failure<ItemResponse>(saveResult.Error);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(item.ToResponse());
    }
}
