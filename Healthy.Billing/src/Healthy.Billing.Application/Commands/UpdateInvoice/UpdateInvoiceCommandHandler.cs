using Healthy.Shared.Application.Common;
using Healthy.Billing.Application.DTOs;
using Healthy.Billing.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Billing.Domain.Repositories;

namespace Healthy.Billing.Application.Commands.UpdateInvoice;

/// <summary>
/// Handler for updating an invoice.
/// </summary>
public sealed class UpdateInvoiceCommandHandler(
    IInvoiceRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateInvoiceCommand, Result<InvoiceResponse>>
{
    public async Task<Result<InvoiceResponse>> Handle(UpdateInvoiceCommand request, CancellationToken cancellationToken)
    {
        var getResult = await repository.GetByIdAsync(request.InvoiceId, cancellationToken);
        if (getResult.IsFailure)
            return Result.Failure<InvoiceResponse>(getResult.Error);

        var invoice = getResult.Value;

        var updateResult = invoice.Update(
            request.Status,
            request.Amount,
            request.Currency,
            request.DueDate,
            request.Description);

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
