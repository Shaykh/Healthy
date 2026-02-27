using Healthy.Billing.Domain;
using Healthy.Billing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shouldly;
using Xunit;
using InvoiceAggregate = Healthy.Billing.Domain.Aggregates.Invoice;

namespace Healthy.Billing.Infrastructure.Tests.Persistence;

public class BillingDbContextTests : IDisposable
{
    private readonly BillingDbContext _context;

    public BillingDbContextTests()
    {
        var options = new DbContextOptionsBuilder<BillingDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _context = new BillingDbContext(options);
        _context.Database.EnsureCreated();
    }

    [Fact]
    public void Invoices_DbSet_IsAvailable()
    {
        _context.Invoices.ShouldNotBeNull();
    }

    [Fact]
    public async Task GivenInvoice_WhenAdded_ThenCanBeQueried()
    {
        var invoice = InvoiceAggregate.Create(
            Guid.NewGuid(),
            "INV-2025-00001",
            InvoiceStatus.Draft,
            100m,
            "USD").Value;

        await _context.Invoices.AddAsync(invoice);
        await _context.SaveChangesAsync();

        var found = await _context.Invoices.FirstOrDefaultAsync(i => i.InvoiceNumber == "INV-2025-00001");
        found.ShouldNotBeNull();
        found!.Amount.ShouldBe(100m);
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}
