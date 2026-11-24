using Healthy.Billing.Domain;
using Healthy.Shared.Application.Cqrs;
using Healthy.Billing.Application.DTOs;
using Healthy.Billing.Application.Mappings;
using Healthy.Shared.Domain.Common;
using Healthy.Billing.Domain.Repositories;
using InvoiceAggregate = Healthy.Billing.Domain.Aggregates.Invoice;
using IDomainEventDispatcher = Healthy.Shared.Application.Common.IDomainEventDispatcher;
using IUnitOfWork = Healthy.Shared.Application.Common.IUnitOfWork;
using UniqueConstraintViolationException = Healthy.Shared.Application.Common.UniqueConstraintViolationException;

namespace Healthy.Billing.Application.Commands.CreateInvoice;

/// <summary>
/// Handler for creating a new invoice.
/// </summary>
public sealed class CreateInvoiceCommandHandler(
    IInvoiceRepository repository,
    IDomainEventDispatcher eventDispatcher,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateInvoiceCommand, Result<InvoiceResponse>>
{
    public async Task<Result<InvoiceResponse>> HandleAsync(CreateInvoiceCommand command, CancellationToken cancellationToken)
    {
        // D9 : un pré-contrôle par clé métier positif est un doublon (effet d'idempotence déjà présent), pas un conflit.
        if (await AppointmentAlreadyInvoicedAsync(command, cancellationToken))
            return Result.Failure<InvoiceResponse>(Error.Duplicate("An invoice already exists for this appointment."));

        var year = DateTime.UtcNow.Year;
        var nextNumberResult = await repository.GetNextInvoiceNumberInYearAsync(year, cancellationToken);
        if (nextNumberResult.IsFailure)
            return Result.Failure<InvoiceResponse>(nextNumberResult.Error);

        var invoiceNumber = $"INV-{year}-{nextNumberResult.Value:D5}";

        var existsResult = await repository.ExistsByInvoiceNumberAsync(invoiceNumber, null, cancellationToken);
        if (existsResult.IsSuccess && existsResult.Value)
        {
            // Course concurrente : le numéro a pu être pris, entre la lecture du prochain numéro et ce contrôle, par une création
            // gagnante pour le même rendez-vous. On rejoue le pré-contrôle par clé métier avant de conclure au conflit (D9).
            if (await AppointmentAlreadyInvoicedAsync(command, cancellationToken))
                return Result.Failure<InvoiceResponse>(Error.Duplicate("An invoice already exists for this appointment."));

            return Result.Failure<InvoiceResponse>(Error.Conflict($"Invoice number {invoiceNumber} already exists."));
        }

        var createResult = InvoiceAggregate.Create(
            command.PatientId,
            invoiceNumber,
            command.Status,
            command.Amount,
            command.Currency,
            command.IssueDate,
            command.DueDate,
            command.Description,
            command.AppointmentId);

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
            if (IsAppointmentIndex(ex.ConstraintName) || await AppointmentAlreadyInvoicedAsync(command, cancellationToken))
                return Result.Failure<InvoiceResponse>(Error.Duplicate("An invoice already exists for this appointment."));

            return Result.Failure<InvoiceResponse>(
                Error.Conflict($"Invoice could not be created because of a uniqueness conflict ({ex.ConstraintName ?? "unknown"})."));
        }

        return Result.Success(invoice.ToResponse());
    }

    /// <summary>
    /// Pré-contrôle par clé métier (D6) : vrai si la commande est liée à un rendez-vous qui a déjà une facture, quel que soit son statut.
    /// </summary>
    private async Task<bool> AppointmentAlreadyInvoicedAsync(CreateInvoiceCommand command, CancellationToken cancellationToken)
    {
        if (!command.AppointmentId.HasValue)
            return false;

        var existing = await repository.GetByAppointmentIdAsync(command.AppointmentId.Value, cancellationToken);
        return existing.IsSuccess && existing.Value is not null;
    }

    /// <summary>
    /// Index d'idempotence « une facture par rendez-vous » (tous statuts, D6).
    /// </summary>
    private static bool IsAppointmentIndex(string? constraintName) =>
        constraintName is "IX_Invoices_AppointmentId_Unique";
}
