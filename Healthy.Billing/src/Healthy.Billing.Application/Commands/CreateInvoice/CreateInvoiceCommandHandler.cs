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
        // D9 : un pré-contrôle par clé métier positif est un doublon (effet d'idempotence déjà présent), pas un conflit.
        if (await AppointmentAlreadyInvoicedAsync(request, cancellationToken))
            return Result.Failure<InvoiceResponse>(Error.Duplicate("A draft invoice already exists for this appointment."));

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

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintViolationException ex)
        {
            // D8, D9 : un index d'idempotence (une facture par rendez-vous) signale un doublon concurrent. Deux créations simultanées lisent
            // le même numéro de facture : PostgreSQL peut alors signaler la collision de numéro avant l'index du rendez-vous. Dans ce cas,
            // on rejoue le pré-contrôle par clé métier : s'il est positif, le gagnant a déjà créé la facture (Duplicate) ; sinon la contrainte
            // est un conflit transitoire, réessayé par le consommateur.
            if (IsAppointmentIndex(ex.ConstraintName) || await AppointmentAlreadyInvoicedAsync(request, cancellationToken))
                return Result.Failure<InvoiceResponse>(Error.Duplicate("An invoice already exists for this appointment."));

            return Result.Failure<InvoiceResponse>(
                Error.Conflict($"Invoice could not be created because of a uniqueness conflict ({ex.ConstraintName ?? "unknown"})."));
        }

        return Result.Success(invoice.ToResponse());
    }

    /// <summary>
    /// Pré-contrôle par clé métier : vrai si la commande crée un brouillon lié à un rendez-vous qui a déjà un brouillon.
    /// La tâche 7 l'étend à une facture de n'importe quel statut.
    /// </summary>
    private async Task<bool> AppointmentAlreadyInvoicedAsync(CreateInvoiceCommand request, CancellationToken cancellationToken)
    {
        if (request.Status != InvoiceStatus.Draft || !request.AppointmentId.HasValue)
            return false;

        var existingDraft = await repository.GetDraftByAppointmentIdAsync(request.AppointmentId.Value, cancellationToken);
        return existingDraft.IsSuccess && existingDraft.Value is not null;
    }

    /// <summary>
    /// Index d'idempotence « une facture par rendez-vous ». <c>IX_Invoices_AppointmentId_Draft_Unique</c> est l'index actuel (brouillons seuls) ;
    /// la tâche 7 le remplace par <c>IX_Invoices_AppointmentId_Unique</c> (tous statuts).
    /// </summary>
    private static bool IsAppointmentIndex(string? constraintName) =>
        constraintName is "IX_Invoices_AppointmentId_Unique" or "IX_Invoices_AppointmentId_Draft_Unique";
}
