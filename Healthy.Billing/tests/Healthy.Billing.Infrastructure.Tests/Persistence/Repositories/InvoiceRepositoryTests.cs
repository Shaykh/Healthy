using Healthy.Billing.Domain;
using Healthy.Billing.Infrastructure.Persistence;
using Healthy.Billing.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shouldly;
using Xunit;
using InvoiceAggregate = Healthy.Billing.Domain.Aggregates.Invoice;

namespace Healthy.Billing.Infrastructure.Tests.Persistence.Repositories;

public class InvoiceRepositoryTests : IDisposable
{
    private readonly BillingDbContext _context;
    private readonly InvoiceRepository _repository;

    public InvoiceRepositoryTests()
    {
        var options = new DbContextOptionsBuilder<BillingDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _context = new BillingDbContext(options);
        _repository = new InvoiceRepository(_context);
        _context.Database.EnsureCreated();
    }

    [Fact]
    public async Task GivenExistingInvoice_WhenGettingById_ThenReturnsInvoice()
    {
        var invoice = CreateTestInvoice();
        await _context.Invoices.AddAsync(invoice);
        await _context.SaveChangesAsync();

        var result = await _repository.GetByIdAsync(invoice.Id);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.Id.ShouldBe(invoice.Id);
        result.Value.InvoiceNumber.ShouldBe(invoice.InvoiceNumber);
    }

    [Fact]
    public async Task GivenNonExistentId_WhenGettingById_ThenReturnsNotFound()
    {
        var result = await _repository.GetByIdAsync(Guid.NewGuid());
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }

    [Fact]
    public async Task GivenInvoice_WhenAdding_ThenInvoiceIsPersisted()
    {
        var invoice = CreateTestInvoice();
        var result = await _repository.AddAsync(invoice);
        result.IsSuccess.ShouldBeTrue();
        (await _context.Invoices.FindAsync(invoice.Id)).ShouldNotBeNull();
    }

    [Fact]
    public async Task GivenExistingInvoice_WhenDeleting_ThenInvoiceIsSoftDeleted()
    {
        var invoice = CreateTestInvoice();
        await _context.Invoices.AddAsync(invoice);
        await _context.SaveChangesAsync();

        await _repository.DeleteAsync(invoice);

        var deleted = await _context.Invoices.IgnoreQueryFilters().FirstOrDefaultAsync(i => i.Id == invoice.Id);
        deleted.ShouldNotBeNull();
        deleted!.DeletedAt.ShouldNotBeNull();
    }

    /// <summary>
    /// REV-02-004 : l'index <c>IX_Invoices_AppointmentId_Unique</c> compte aussi les factures supprimées logiquement ; le pré-contrôle doit donc
    /// les trouver (sinon l'API répondrait 409 « une facture existe déjà » alors qu'aucune facture n'est visible, après un aller-retour inutile).
    /// </summary>
    [Fact]
    public async Task Given_SoftDeletedInvoice_When_GettingByAppointmentId_Then_Found()
    {
        var appointmentId = Guid.NewGuid();
        var invoice = InvoiceAggregate.Create(Guid.NewGuid(), "INV-2025-00009", InvoiceStatus.Draft, 100m, "USD", null, null, null, appointmentId).Value;
        await _context.Invoices.AddAsync(invoice);
        await _context.SaveChangesAsync();
        await _repository.DeleteAsync(invoice);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var result = await _repository.GetByAppointmentIdAsync(appointmentId);

        result.IsSuccess.ShouldBeTrue("a soft-deleted invoice still holds the unique appointment key");
        result.Value!.Id.ShouldBe(invoice.Id);
    }

    [Fact]
    public async Task Given_NoInvoiceForAppointment_When_GettingByAppointmentId_Then_NotFound()
    {
        var result = await _repository.GetByAppointmentIdAsync(Guid.NewGuid());

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }

    [Fact]
    public async Task GivenInvoicesWithStatus_WhenGettingWithStatusFilter_ThenReturnsMatching()
    {
        var i1 = CreateTestInvoice(invoiceNumber: "INV-2025-00001", status: InvoiceStatus.Draft);
        var i2 = CreateTestInvoice(invoiceNumber: "INV-2025-00002", status: InvoiceStatus.Paid);
        await _context.Invoices.AddRangeAsync(i1, i2);
        await _context.SaveChangesAsync();

        var result = await _repository.GetAsync(status: InvoiceStatus.Paid, page: 1, pageSize: 20);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Count().ShouldBe(1);
        result.Value.Single().Status.ShouldBe(InvoiceStatus.Paid);
    }

    [Fact]
    public async Task GivenInvoicesWithPatientId_WhenGettingWithPatientIdFilter_ThenReturnsMatching()
    {
        var patientId = Guid.NewGuid();
        var i1 = CreateTestInvoice(patientId: patientId, invoiceNumber: "INV-2025-00001");
        var i2 = CreateTestInvoice(invoiceNumber: "INV-2025-00002"); // different patient
        await _context.Invoices.AddRangeAsync(i1, i2);
        await _context.SaveChangesAsync();

        var result = await _repository.GetAsync(patientId: patientId, page: 1, pageSize: 20);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Count().ShouldBe(1);
        result.Value.Single().PatientId.ShouldBe(patientId);
    }

    [Fact]
    public async Task GivenInvoicesInDb_WhenGettingTotalCount_ThenReturnsCount()
    {
        var i1 = CreateTestInvoice(invoiceNumber: "INV-2025-00001");
        var i2 = CreateTestInvoice(invoiceNumber: "INV-2025-00002");
        await _context.Invoices.AddRangeAsync(i1, i2);
        await _context.SaveChangesAsync();

        var result = await _repository.GetTotalCountAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(2);
    }

    [Fact]
    public async Task GivenInvoicesInYear_WhenGettingNextInvoiceNumber_ThenReturnsNextSequence()
    {
        var invoice = CreateTestInvoice(invoiceNumber: "INV-2025-00001");
        await _context.Invoices.AddAsync(invoice);
        await _context.SaveChangesAsync();

        var result = await _repository.GetNextInvoiceNumberInYearAsync(2025);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(2);
    }

    /// <summary>AN-01 (D19) : le numéro suivant tient compte des lignes supprimées logiquement (l'index unique les couvre).</summary>
    [Fact]
    public async Task Given_SoftDeletedNumberInYear_When_GettingNextNumber_Then_ReturnsNumberAfterHighestIncludingDeleted()
    {
        var first = CreateTestInvoice(invoiceNumber: "INV-2025-00001");
        var second = CreateTestInvoice(invoiceNumber: "INV-2025-00002");
        await _context.Invoices.AddRangeAsync(first, second);
        await _context.SaveChangesAsync();
        await _repository.DeleteAsync(second);
        await _context.SaveChangesAsync();

        var result = await _repository.GetNextInvoiceNumberInYearAsync(2025);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(3);
    }

    [Fact]
    public async Task Given_HighestNumberSoftDeletedWithGap_When_GettingNextNumber_Then_ReturnsNumberAfterHighest()
    {
        var first = CreateTestInvoice(invoiceNumber: "INV-2025-00001");
        var third = CreateTestInvoice(invoiceNumber: "INV-2025-00003");
        await _context.Invoices.AddRangeAsync(first, third);
        await _context.SaveChangesAsync();
        await _repository.DeleteAsync(third);
        await _context.SaveChangesAsync();

        var result = await _repository.GetNextInvoiceNumberInYearAsync(2025);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(4);
    }

    [Fact]
    public async Task Given_NumbersOfAnotherYear_When_GettingNextNumber_Then_OtherYearIsIgnored()
    {
        var current = CreateTestInvoice(invoiceNumber: "INV-2025-00002");
        var previous = CreateTestInvoice(invoiceNumber: "INV-2024-00009");
        await _context.Invoices.AddRangeAsync(current, previous);
        await _context.SaveChangesAsync();

        var result = await _repository.GetNextInvoiceNumberInYearAsync(2025);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(3);
    }

    /// <summary>AN-01 (D19) : au-delà de 99 999, le suffixe compte 6 chiffres ; le plus grand numéro est pris par longueur puis par valeur, pas par ordre lexicographique.</summary>
    [Fact]
    public async Task Given_SixDigitSuffix_When_GettingNextNumber_Then_ReturnsNumberAfterNumericHighest()
    {
        var five = CreateTestInvoice(invoiceNumber: "INV-2025-99999");
        var six = CreateTestInvoice(invoiceNumber: "INV-2025-100000");
        await _context.Invoices.AddRangeAsync(five, six);
        await _context.SaveChangesAsync();

        var result = await _repository.GetNextInvoiceNumberInYearAsync(2025);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(100001);
    }

    [Fact]
    public async Task Given_NonNumericSuffix_When_GettingNextNumber_Then_ReturnsInternalFailure()
    {
        var odd = CreateTestInvoice(invoiceNumber: "INV-2025-ABCDE");
        await _context.Invoices.AddAsync(odd);
        await _context.SaveChangesAsync();

        var result = await _repository.GetNextInvoiceNumberInYearAsync(2025);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Internal);
    }

    [Fact]
    public async Task GivenInvoiceNumberExists_WhenCheckingExists_ThenReturnsTrue()
    {
        var invoice = CreateTestInvoice(invoiceNumber: "INV-2025-00001");
        await _context.Invoices.AddAsync(invoice);
        await _context.SaveChangesAsync();

        var result = await _repository.ExistsByInvoiceNumberAsync("INV-2025-00001", null);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenInvoiceNumberDoesNotExist_WhenCheckingExists_ThenReturnsFalse()
    {
        var result = await _repository.ExistsByInvoiceNumberAsync("INV-2025-99999", null);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeFalse();
    }

    [Fact]
    public async Task GivenExistingInvoice_WhenUpdating_ThenChangesArePersisted()
    {
        var invoice = CreateTestInvoice();
        await _context.Invoices.AddAsync(invoice);
        await _context.SaveChangesAsync();

        var domainUpdateResult = invoice.Update(InvoiceStatus.Paid, 250m, "EUR", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)), "Updated desc");
        domainUpdateResult.IsSuccess.ShouldBeTrue();

        var updateResult = await _repository.UpdateAsync(invoice);
        updateResult.IsSuccess.ShouldBeTrue();
        var found = await _context.Invoices.FirstOrDefaultAsync(i => i.Id == invoice.Id);
        found.ShouldNotBeNull();
        found!.Status.ShouldBe(InvoiceStatus.Paid);
        found.Amount.ShouldBe(250m);
        found.Currency.ShouldBe("EUR");
    }

    private static InvoiceAggregate CreateTestInvoice(
        Guid? patientId = null,
        string invoiceNumber = "INV-2025-00001",
        InvoiceStatus status = InvoiceStatus.Draft,
        decimal amount = 100m)
    {
        var result = InvoiceAggregate.Create(
            patientId ?? Guid.NewGuid(),
            invoiceNumber,
            status,
            amount,
            "USD",
            DateOnly.FromDateTime(DateTime.UtcNow),
            null,
            null);
        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}
