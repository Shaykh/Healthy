using Healthy.Shared.Domain.Common;
using Healthy.Billing.Domain;
using InvoiceAggregate = Healthy.Billing.Domain.Aggregates.Invoice;

namespace Healthy.Billing.Domain.Repositories;

/// <summary>
/// Repository interface for invoice aggregate.
/// </summary>
public interface IInvoiceRepository
{
    Task<Result<InvoiceAggregate>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Renvoie la facture liée au rendez-vous, quel que soit son statut, y compris supprimée logiquement (clé métier d'idempotence, D6 ; REV-02-004).
    /// </summary>
    Task<Result<InvoiceAggregate>> GetByAppointmentIdAsync(Guid appointmentId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the draft invoice linked to the given appointment, if any.
    /// </summary>
    Task<Result<InvoiceAggregate>> GetDraftByAppointmentIdAsync(Guid appointmentId, CancellationToken cancellationToken = default);

    Task<Result<IEnumerable<InvoiceAggregate>>> GetAsync(
        Guid? patientId = null,
        InvoiceStatus? status = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    Task<Result<int>> GetTotalCountAsync(
        Guid? patientId = null,
        InvoiceStatus? status = null,
        CancellationToken cancellationToken = default);

    Task<Result<int>> GetNextInvoiceNumberInYearAsync(int year, CancellationToken cancellationToken = default);

    Task<Result<bool>> ExistsByInvoiceNumberAsync(string invoiceNumber, Guid? excludeInvoiceId = null, CancellationToken cancellationToken = default);

    Task<Result<InvoiceAggregate>> AddAsync(InvoiceAggregate invoice, CancellationToken cancellationToken = default);

    Task<Result> UpdateAsync(InvoiceAggregate invoice, CancellationToken cancellationToken = default);

    Task<Result> DeleteAsync(InvoiceAggregate invoice, CancellationToken cancellationToken = default);
}
