using Healthy.Billing.Domain;
using Healthy.Shared.Domain.Common;
using InvoiceAggregate = Healthy.Billing.Domain.Aggregates.Invoice;

namespace Healthy.Billing.Domain.Repositories;

/// <summary>
/// Interface du repository de l'agrégat facture.
/// </summary>
public interface IInvoiceRepository
{
    Task<Result<InvoiceAggregate>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retourne la facture liée au rendez-vous, quel que soit son statut, y compris supprimée logiquement (clé métier d'idempotence, D6 ; REV-02-004).
    /// </summary>
    Task<Result<InvoiceAggregate>> GetByAppointmentIdAsync(Guid appointmentId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtient la facture brouillon liée au rendez-vous donné, s'il y en a une.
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

    /// <summary>
    /// Retourne le prochain numéro de séquence de facture de l'année donnée : plus grand numéro existant du préfixe <c>INV-&lt;année&gt;-</c> + 1, ou 1 s'il n'y en a aucun.
    /// Les lignes supprimées logiquement sont prises en compte (l'index unique les couvre encore). Échec <c>Internal</c> si un suffixe n'est pas numérique.
    /// </summary>
    Task<Result<int>> GetNextInvoiceNumberInYearAsync(int year, CancellationToken cancellationToken = default);

    Task<Result<bool>> ExistsByInvoiceNumberAsync(string invoiceNumber, Guid? excludeInvoiceId = null, CancellationToken cancellationToken = default);

    Task<Result<InvoiceAggregate>> AddAsync(InvoiceAggregate invoice, CancellationToken cancellationToken = default);

    Task<Result> UpdateAsync(InvoiceAggregate invoice, CancellationToken cancellationToken = default);

    Task<Result> DeleteAsync(InvoiceAggregate invoice, CancellationToken cancellationToken = default);
}
