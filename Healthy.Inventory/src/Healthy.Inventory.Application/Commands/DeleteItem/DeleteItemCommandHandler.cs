using Healthy.Shared.Application.Common;
using Healthy.Shared.Domain.Common;
using Healthy.Inventory.Domain.Repositories;

namespace Healthy.Inventory.Application.Commands.DeleteItem;

public sealed class DeleteItemCommandHandler(
    IInventoryItemRepository repository,
    IUnitOfWork unitOfWork) : ICommandHandler<DeleteItemCommand, Result>
{
    public async Task<Result> Handle(DeleteItemCommand request, CancellationToken cancellationToken)
    {
        var getResult = await repository.GetByIdAsync(request.ItemId, cancellationToken);
        if (getResult.IsFailure)
            return Result.Failure(getResult.Error);

        var item = getResult.Value;
        var deleteResult = await repository.DeleteAsync(item, cancellationToken);
        if (deleteResult.IsFailure)
            return deleteResult;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
