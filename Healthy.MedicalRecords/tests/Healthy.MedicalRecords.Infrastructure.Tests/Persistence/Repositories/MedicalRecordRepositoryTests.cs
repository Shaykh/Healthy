using Healthy.MedicalRecords.Infrastructure.Persistence;
using Healthy.MedicalRecords.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shouldly;
using MedicalRecordAggregate = Healthy.MedicalRecords.Domain.Aggregates.MedicalRecord;

namespace Healthy.MedicalRecords.Infrastructure.Tests.Persistence.Repositories;

public class MedicalRecordRepositoryTests : IDisposable
{
    private readonly MedicalRecordDbContext _context;
    private readonly MedicalRecordRepository _repository;

    public MedicalRecordRepositoryTests()
    {
        var options = new DbContextOptionsBuilder<MedicalRecordDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _context = new MedicalRecordDbContext(options);
        _repository = new MedicalRecordRepository(_context);
        _context.Database.EnsureCreated();
    }

    [Fact]
    public async Task GivenExistingRecord_WhenGettingById_ThenReturnsRecord()
    {
        var record = CreateTestRecord();
        await _context.MedicalRecords.AddAsync(record);
        await _context.SaveChangesAsync();

        var result = await _repository.GetByIdAsync(record.Id);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Id.ShouldBe(record.Id);
        result.Value.Title.ShouldBe(record.Title);
    }

    [Fact]
    public async Task GivenNonExistentId_WhenGettingById_ThenReturnsNotFound()
    {
        var result = await _repository.GetByIdAsync(Guid.NewGuid());
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }

    [Fact]
    public async Task GivenRecordsForPatient_WhenGettingByPatientId_ThenReturnsMatching()
    {
        var patientId = Guid.NewGuid();
        var r1 = CreateTestRecord(patientId, "Diagnosis");
        var r2 = CreateTestRecord(patientId, "Treatment");
        await _context.MedicalRecords.AddRangeAsync(r1, r2);
        await _context.SaveChangesAsync();

        var result = await _repository.GetByPatientIdAsync(patientId, null, 1, 20);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Count().ShouldBe(2);
    }

    [Fact]
    public async Task GivenRecordsForPatient_WhenGettingTotalCountByPatientId_ThenReturnsCount()
    {
        var patientId = Guid.NewGuid();
        var r1 = CreateTestRecord(patientId, "Diagnosis");
        var r2 = CreateTestRecord(patientId, "Treatment");
        await _context.MedicalRecords.AddRangeAsync(r1, r2);
        await _context.SaveChangesAsync();

        var result = await _repository.GetTotalCountByPatientIdAsync(patientId);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(2);
    }

    [Fact]
    public async Task GivenRecordTypeFilter_WhenGettingByPatientId_ThenReturnsOnlyMatchingType()
    {
        var patientId = Guid.NewGuid();
        var r1 = CreateTestRecord(patientId, "Diagnosis");
        var r2 = CreateTestRecord(patientId, "Treatment");
        await _context.MedicalRecords.AddRangeAsync(r1, r2);
        await _context.SaveChangesAsync();

        var result = await _repository.GetByPatientIdAsync(patientId, "Diagnosis", 1, 20);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Count().ShouldBe(1);
        result.Value.Single().RecordType.ShouldBe("Diagnosis");
    }

    [Fact]
    public async Task GivenRecord_WhenAdding_ThenRecordIsPersisted()
    {
        var record = CreateTestRecord();
        var result = await _repository.AddAsync(record);
        result.IsSuccess.ShouldBeTrue();
        (await _context.MedicalRecords.FindAsync(record.Id)).ShouldNotBeNull();
    }

    [Fact]
    public async Task GivenExistingRecord_WhenDeleting_ThenRecordIsSoftDeleted()
    {
        var record = CreateTestRecord();
        await _context.MedicalRecords.AddAsync(record);
        await _context.SaveChangesAsync();

        await _repository.DeleteAsync(record);

        var deleted = await _context.MedicalRecords.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.Id == record.Id);
        deleted.ShouldNotBeNull();
        deleted!.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task Given_RegistrationRecordExists_When_CheckingRegistration_Then_ReturnsTrue()
    {
        var patientId = Guid.NewGuid();
        await _context.MedicalRecords.AddAsync(CreateTestRecord(patientId, "Registration"));
        await _context.SaveChangesAsync();

        var result = await _repository.ExistsRegistrationForPatientAsync(patientId);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeTrue();
    }

    [Fact]
    public async Task Given_OnlyOtherRecordTypeOrOtherPatient_When_CheckingRegistration_Then_ReturnsFalse()
    {
        var patientId = Guid.NewGuid();
        await _context.MedicalRecords.AddAsync(CreateTestRecord(patientId, "Diagnosis"));
        await _context.MedicalRecords.AddAsync(CreateTestRecord(Guid.NewGuid(), "Registration"));
        await _context.SaveChangesAsync();

        var result = await _repository.ExistsRegistrationForPatientAsync(patientId);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeFalse();
    }

    [Fact]
    public async Task Given_SoftDeletedRegistrationRecord_When_CheckingRegistration_Then_ReturnsTrueBecauseTheUniqueIndexStillApplies()
    {
        var patientId = Guid.NewGuid();
        var record = CreateTestRecord(patientId, "Registration");
        await _context.MedicalRecords.AddAsync(record);
        await _context.SaveChangesAsync();
        await _repository.DeleteAsync(record);
        await _context.SaveChangesAsync();

        var result = await _repository.ExistsRegistrationForPatientAsync(patientId);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeTrue();
    }

    private static MedicalRecordAggregate CreateTestRecord(Guid? patientId = null, string recordType = "Diagnosis")
    {
        var result = MedicalRecordAggregate.Create(
            patientId ?? Guid.NewGuid(),
            recordType,
            "Title",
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
