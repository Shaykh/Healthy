using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Billing.Domain.Repositories;
using IUnitOfWork = Healthy.Shared.Application.Common.IUnitOfWork;

namespace Healthy.Billing.Application.Commands.DeleteInvoice;

/// <summary>
/// Handler for deleting an invoice.
/// </summary>
public sealed class DeleteInvoiceCommandHandler(IInvoiceRepository repository, IUnitOfWork unitOfWork) : ICommandHandler<DeleteInvoiceCommand, Result>
{
    public async Task<Result> HandleAsync(DeleteInvoiceCommand command, CancellationToken cancellationToken)
    {
        var getResult = await repository.GetByIdAsync(command.InvoiceId, cancellationToken);
        if (getResult.IsFailure)
            return Result.Failure(getResult.Error);

        var invoice = getResult.Value;
        var deleteResult = await repository.DeleteAsync(invoice, cancellationToken);
        if (deleteResult.IsFailure)
            return deleteResult;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
