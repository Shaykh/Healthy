using Healthy.Billing.Domain;
using Healthy.Shared.Application.Common;
using Healthy.Billing.Application.DTOs;
using Healthy.Billing.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Billing.Domain.Repositories;
using InvoiceAggregate = Healthy.Billing.Domain.Aggregates.Invoice;

namespace Healthy.Billing.Application.Commands.CreateInvoice;

/// <summary>
/// Handler for creating a new invoice.
/// </summary>
public sealed class CreateInvoiceCommandHandler(
    IInvoiceRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateInvoiceCommand, Result<InvoiceResponse>>
{
    public async Task<Result<InvoiceResponse>> Handle(CreateInvoiceCommand request, CancellationToken cancellationToken)
    {
        if (request.Status == InvoiceStatus.Draft && request.AppointmentId.HasValue)
        {
            var existingDraft = await repository.GetDraftByAppointmentIdAsync(request.AppointmentId.Value, cancellationToken);
            if (existingDraft.IsSuccess && existingDraft.Value is not null)
                return Result.Failure<InvoiceResponse>(Error.Conflict("A draft invoice already exists for this appointment."));
        }

        var year = DateTime.UtcNow.Year;
        var nextNumberResult = await repository.GetNextInvoiceNumberInYearAsync(year, cancellationToken);
        if (nextNumberResult.IsFailure)
            return Result.Failure<InvoiceResponse>(nextNumberResult.Error);

        var invoiceNumber = $"INV-{year}-{nextNumberResult.Value:D5}";

        var existsResult = await repository.ExistsByInvoiceNumberAsync(invoiceNumber, null, cancellationToken);
        if (existsResult.IsSuccess && existsResult.Value)
            return Result.Failure<InvoiceResponse>(Error.Conflict($"Invoice number {invoiceNumber} already exists."));

        var createResult = InvoiceAggregate.Create(
            request.PatientId,
            invoiceNumber,
            request.Status,
            request.Amount,
            request.Currency,
            request.IssueDate,
            request.DueDate,
            request.Description,
            request.AppointmentId);

        if (createResult.IsFailure)
            return Result.Failure<InvoiceResponse>(createResult.Error);

        var invoice = createResult.Value;

        var addResult = await repository.AddAsync(invoice, cancellationToken);
        if (addResult.IsFailure)
            return Result.Failure<InvoiceResponse>(addResult.Error);

        invoice = addResult.Value;

        await eventDispatcher.DispatchAsync(invoice.DomainEvents, cancellationToken);
        invoice.ClearDomainEvents();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(invoice.ToResponse());
    }
}
