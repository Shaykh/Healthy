using System.Globalization;
using Healthy.Shared.Domain.Common;
using Healthy.Billing.Domain;
using Healthy.Billing.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using InvoiceAggregate = Healthy.Billing.Domain.Aggregates.Invoice;

namespace Healthy.Billing.Infrastructure.Persistence.Repositories;

/// <summary>
/// Entity Framework Core implementation of the invoice repository.
/// </summary>
public sealed class InvoiceRepository(BillingDbContext context) : IInvoiceRepository
{
    private readonly BillingDbContext _context = context;

    public async Task<Result<InvoiceAggregate>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var invoice = await _context.Invoices
                .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

            if (invoice == null)
                return Result.Failure<InvoiceAggregate>(Error.NotFound("Invoice", id));

            return Result.Success(invoice);
        }
        catch (Exception ex)
        {
            return Result.Failure<InvoiceAggregate>(new Error("Internal", $"Error retrieving invoice: {ex.Message}"));
        }
    }

    public async Task<Result<InvoiceAggregate>> GetByAppointmentIdAsync(Guid appointmentId, CancellationToken cancellationToken = default)
    {
        try
        {
            // IgnoreQueryFilters : l'index unique IX_Invoices_AppointmentId_Unique ne tient pas compte de la suppression logique
            // (même choix que MedicalRecords, REV-02-004) ; le pré-contrôle trouve donc aussi une facture supprimée logiquement.
            var invoice = await _context.Invoices
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(i => i.AppointmentId == appointmentId, cancellationToken);

            if (invoice == null)
                return Result.Failure<InvoiceAggregate>(Error.NotFound("Invoice", appointmentId));

            return Result.Success(invoice);
        }
        catch (Exception ex)
        {
            return Result.Failure<InvoiceAggregate>(new Error("Internal", $"Error retrieving invoice by appointment: {ex.Message}"));
        }
    }

    public async Task<Result<InvoiceAggregate>> GetDraftByAppointmentIdAsync(Guid appointmentId, CancellationToken cancellationToken = default)
    {
        try
        {
            var invoice = await _context.Invoices
                .FirstOrDefaultAsync(
                    i => i.AppointmentId == appointmentId && i.Status == InvoiceStatus.Draft,
                    cancellationToken);

            if (invoice == null)
                return Result.Failure<InvoiceAggregate>(Error.NotFound("Invoice", appointmentId));

            return Result.Success(invoice);
        }
        catch (Exception ex)
        {
            return Result.Failure<InvoiceAggregate>(new Error("Internal", $"Error retrieving draft invoice by appointment: {ex.Message}"));
        }
    }

    public async Task<Result<IEnumerable<InvoiceAggregate>>> GetAsync(
        Guid? patientId = null,
        InvoiceStatus? status = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.Invoices.AsQueryable();

            if (patientId.HasValue)
                query = query.Where(i => i.PatientId == patientId.Value);

            if (status.HasValue)
                query = query.Where(i => i.Status == status.Value);

            var invoiceList = await query
                .OrderByDescending(i => i.IssueDate)
                .ThenBy(i => i.InvoiceNumber)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            return Result.Success<IEnumerable<InvoiceAggregate>>(invoiceList);
        }
        catch (Exception ex)
        {
            return Result.Failure<IEnumerable<InvoiceAggregate>>(new Error("Internal", $"Error retrieving invoices: {ex.Message}"));
        }
    }

    public async Task<Result<int>> GetTotalCountAsync(
        Guid? patientId = null,
        InvoiceStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.Invoices.AsQueryable();

            if (patientId.HasValue)
                query = query.Where(i => i.PatientId == patientId.Value);

            if (status.HasValue)
                query = query.Where(i => i.Status == status.Value);

            var count = await query.CountAsync(cancellationToken);
            return Result.Success(count);
        }
        catch (Exception ex)
        {
            return Result.Failure<int>(new Error("Internal", $"Error counting invoices: {ex.Message}"));
        }
    }

    public async Task<Result<int>> GetNextInvoiceNumberInYearAsync(int year, CancellationToken cancellationToken = default)
    {
        try
        {
            var prefix = $"INV-{year}-";

            // Les lignes supprimées logiquement sont incluses : l'index unique les couvre encore.
            // Les suffixes sont complétés par des zéros à 5 chiffres au minimum (6 chiffres ou plus au-delà de 99 999) :
            // le tri se fait par longueur puis par valeur, ce qui suit l'ordre numérique (traduit en SQL par length()).
            var highest = await _context.Invoices
                .IgnoreQueryFilters()
                .Where(i => i.InvoiceNumber.StartsWith(prefix))
                .OrderByDescending(i => i.InvoiceNumber.Length)
                .ThenByDescending(i => i.InvoiceNumber)
                .Select(i => i.InvoiceNumber)
                .FirstOrDefaultAsync(cancellationToken);

            if (highest is null)
                return Result.Success(1);

            if (!int.TryParse(highest.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var sequence))
                return Result.Failure<int>(new Error("Internal", $"Error getting next invoice number: unexpected number format '{highest}'"));

            return Result.Success(sequence + 1);
        }
        catch (Exception ex)
        {
            return Result.Failure<int>(new Error("Internal", $"Error getting next invoice number: {ex.Message}"));
        }
    }

    public async Task<Result<bool>> ExistsByInvoiceNumberAsync(string invoiceNumber, Guid? excludeInvoiceId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.Invoices.Where(i => i.InvoiceNumber == invoiceNumber);
            if (excludeInvoiceId.HasValue)
                query = query.Where(i => i.Id != excludeInvoiceId.Value);

            var exists = await query.AnyAsync(cancellationToken);
            return Result.Success(exists);
        }
        catch (Exception ex)
        {
            return Result.Failure<bool>(new Error("Internal", $"Error checking invoice number: {ex.Message}"));
        }
    }

    public async Task<Result<InvoiceAggregate>> AddAsync(InvoiceAggregate invoice, CancellationToken cancellationToken = default)
    {
        try
        {
            await _context.Invoices.AddAsync(invoice, cancellationToken);
            return Result.Success(invoice);
        }
        catch (Exception ex)
        {
            return Result.Failure<InvoiceAggregate>(new Error("Internal", $"Error adding invoice: {ex.Message}"));
        }
    }

    public Task<Result> UpdateAsync(InvoiceAggregate invoice, CancellationToken cancellationToken = default)
    {
        try
        {
            _context.Invoices.Update(invoice);
            return Task.FromResult(Result.Success());
        }
        catch (Exception ex)
        {
            return Task.FromResult(Result.Failure(new Error("Internal", $"Error updating invoice: {ex.Message}")));
        }
    }

    public Task<Result> DeleteAsync(InvoiceAggregate invoice, CancellationToken cancellationToken = default)
    {
        try
        {
            invoice.Delete();
            _context.Invoices.Update(invoice);
            return Task.FromResult(Result.Success());
        }
        catch (Exception ex)
        {
            return Task.FromResult(Result.Failure(new Error("Internal", $"Error deleting invoice: {ex.Message}")));
        }
    }
}
