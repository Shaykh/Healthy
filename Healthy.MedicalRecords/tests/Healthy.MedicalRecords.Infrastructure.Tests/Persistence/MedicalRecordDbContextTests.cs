using Healthy.MedicalRecords.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shouldly;
using MedicalRecordAggregate = Healthy.MedicalRecords.Domain.Aggregates.MedicalRecord;

namespace Healthy.MedicalRecords.Infrastructure.Tests.Persistence;

public class MedicalRecordDbContextTests : IDisposable
{
    private readonly MedicalRecordDbContext _context;

    public MedicalRecordDbContextTests()
    {
        var options = new DbContextOptionsBuilder<MedicalRecordDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _context = new MedicalRecordDbContext(options);
        _context.Database.EnsureCreated();
    }

    [Fact]
    public void GivenDbContext_WhenCreated_ThenMedicalRecordsDbSetIsAvailable()
    {
        _context.MedicalRecords.ShouldNotBeNull();
    }

    [Fact]
    public async Task GivenMedicalRecord_WhenSaving_ThenRecordIsPersisted()
    {
        var record = CreateTestRecord();
        _context.MedicalRecords.Add(record);
        await _context.SaveChangesAsync();

        var saved = await _context.MedicalRecords.FindAsync(record.Id);
        saved.ShouldNotBeNull();
        saved!.Title.ShouldBe(record.Title);
    }

    private static MedicalRecordAggregate CreateTestRecord()
    {
        var result = MedicalRecordAggregate.Create(
            Guid.NewGuid(),
            "Diagnosis",
            "Test",
            "Content",
            DateTime.UtcNow.Date);
        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}
