using Healthy.Shared.Application.Cqrs;
using Healthy.Billing.Application.DTOs;
using Healthy.Billing.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Billing.Domain.Repositories;
using IDomainEventDispatcher = Healthy.Shared.Application.Common.IDomainEventDispatcher;
using IUnitOfWork = Healthy.Shared.Application.Common.IUnitOfWork;

namespace Healthy.Billing.Application.Commands.UpdateInvoice;

/// <summary>
/// Handler for updating an invoice.
/// </summary>
public sealed class UpdateInvoiceCommandHandler(
    IInvoiceRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateInvoiceCommand, Result<InvoiceResponse>>
{
    public async Task<Result<InvoiceResponse>> HandleAsync(UpdateInvoiceCommand command, CancellationToken cancellationToken)
    {
        var getResult = await repository.GetByIdAsync(command.InvoiceId, cancellationToken);
        if (getResult.IsFailure)
            return Result.Failure<InvoiceResponse>(getResult.Error);

        var invoice = getResult.Value;

        var updateResult = invoice.Update(
            command.Status,
            command.Amount,
            command.Currency,
            command.DueDate,
            command.Description);

        if (updateResult.IsFailure)
            return Result.Failure<InvoiceResponse>(updateResult.Error);

        var updateRepoResult = await repository.UpdateAsync(invoice, cancellationToken);
        if (updateRepoResult.IsFailure)
            return Result.Failure<InvoiceResponse>(updateRepoResult.Error);

        await eventDispatcher.DispatchAsync(invoice.DomainEvents, cancellationToken);
        invoice.ClearDomainEvents();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(invoice.ToResponse());
    }
}
