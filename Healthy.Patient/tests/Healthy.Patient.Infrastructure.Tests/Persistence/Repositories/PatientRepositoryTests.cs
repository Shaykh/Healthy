using Healthy.Patient.Infrastructure.Persistence;
using Healthy.Patient.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shouldly;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Infrastructure.Tests.Persistence.Repositories;

/// <summary>
/// Tests unitaires de <c>PatientRepository</c>.
/// Ils utilisent une base InMemory.
/// </summary>
public class PatientRepositoryTests : IDisposable
{
    private readonly PatientDbContext _context;
    private readonly PatientRepository _repository;

    public PatientRepositoryTests()
    {
        var options = new DbContextOptionsBuilder<PatientDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _context = new PatientDbContext(options);
        _repository = new PatientRepository(_context);
        _context.Database.EnsureCreated();
    }

    [Fact]
    public async Task GivenExistingPatient_WhenGettingById_ThenReturnsPatient()
    {
        var patient = CreateTestPatient();
        await _context.Patients.AddAsync(patient);
        await _context.SaveChangesAsync();

        var result = await _repository.GetByIdAsync(patient.Id);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.Id.ShouldBe(patient.Id);
        result.Value.PatientNumber.ShouldBe(patient.PatientNumber);
    }

    [Fact]
    public async Task GivenNonExistentId_WhenGettingById_ThenReturnsNotFoundError()
    {
        var nonExistentId = Guid.NewGuid();

        var result = await _repository.GetByIdAsync(nonExistentId);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }

    [Fact]
    public async Task GivenPatientWithNumber_WhenGettingByPatientNumber_ThenReturnsPatient()
    {
        var patient = CreateTestPatient(patientNumber: "PAT-2025-00042");
        await _context.Patients.AddAsync(patient);
        await _context.SaveChangesAsync();

        var result = await _repository.GetByPatientNumberAsync("PAT-2025-00042");

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value!.Id.ShouldBe(patient.Id);
    }

    [Fact]
    public async Task GivenNoPatientWithNumber_WhenGettingByPatientNumber_ThenReturnsNull()
    {
        var result = await _repository.GetByPatientNumberAsync("PAT-2025-99999");

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeNull();
    }

    [Fact]
    public async Task GivenPatients_WhenGettingWithPagination_ThenReturnsPage()
    {
        var p1 = CreateTestPatient(patientNumber: "PAT-2025-00001", firstName: "Alice");
        var p2 = CreateTestPatient(patientNumber: "PAT-2025-00002", firstName: "Bob");
        var p3 = CreateTestPatient(patientNumber: "PAT-2025-00003", firstName: "Carol");
        await _context.Patients.AddRangeAsync(p1, p2, p3);
        await _context.SaveChangesAsync();

        var result = await _repository.GetAsync(null, page: 1, pageSize: 2);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        var list = result.Value.ToList();
        list.Count.ShouldBe(2);
    }

    [Fact]
    public async Task GivenPatients_WhenGettingWithSearch_ThenReturnsMatching()
    {
        var p1 = CreateTestPatient(patientNumber: "PAT-2025-00001", firstName: "Jane", lastName: "Doe");
        var p2 = CreateTestPatient(patientNumber: "PAT-2025-00002", firstName: "John", lastName: "Smith");
        await _context.Patients.AddRangeAsync(p1, p2);
        await _context.SaveChangesAsync();

        var result = await _repository.GetAsync("Jane", 1, 20);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value.ShouldContain(p => p.FirstName == "Jane");
    }

    [Fact]
    public async Task GivenPatients_WhenGettingTotalCount_ThenReturnsCount()
    {
        var p1 = CreateTestPatient(patientNumber: "PAT-2025-00001");
        var p2 = CreateTestPatient(patientNumber: "PAT-2025-00002");
        await _context.Patients.AddRangeAsync(p1, p2);
        await _context.SaveChangesAsync();

        var result = await _repository.GetTotalCountAsync(null);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(2);
    }

    [Fact]
    public async Task GivenPatientsInYear_WhenGettingNextPatientNumber_ThenReturnsNextSequence()
    {
        var p1 = CreateTestPatient(patientNumber: "PAT-2025-00001");
        var p2 = CreateTestPatient(patientNumber: "PAT-2025-00002");
        await _context.Patients.AddRangeAsync(p1, p2);
        await _context.SaveChangesAsync();

        var result = await _repository.GetNextPatientNumberInYearAsync(2025);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(3);
    }

    [Fact]
    public async Task GivenNoPatientsInYear_WhenGettingNextPatientNumber_ThenReturnsOne()
    {
        var result = await _repository.GetNextPatientNumberInYearAsync(2026);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(1);
    }

    /// <summary>AN-01 (D19) : le numéro suivant tient compte des lignes supprimées logiquement (l'index unique les couvre).</summary>
    [Fact]
    public async Task Given_SoftDeletedNumberInYear_When_GettingNextNumber_Then_ReturnsNumberAfterHighestIncludingDeleted()
    {
        var first = CreateTestPatient(patientNumber: "PAT-2025-00001");
        var second = CreateTestPatient(patientNumber: "PAT-2025-00002");
        await _context.Patients.AddRangeAsync(first, second);
        await _context.SaveChangesAsync();
        await _repository.DeleteAsync(second);
        await _context.SaveChangesAsync();

        var result = await _repository.GetNextPatientNumberInYearAsync(2025);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(3);
    }

    [Fact]
    public async Task Given_HighestNumberSoftDeletedWithGap_When_GettingNextNumber_Then_ReturnsNumberAfterHighest()
    {
        var first = CreateTestPatient(patientNumber: "PAT-2025-00001");
        var third = CreateTestPatient(patientNumber: "PAT-2025-00003");
        await _context.Patients.AddRangeAsync(first, third);
        await _context.SaveChangesAsync();
        await _repository.DeleteAsync(third);
        await _context.SaveChangesAsync();

        var result = await _repository.GetNextPatientNumberInYearAsync(2025);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(4);
    }

    [Fact]
    public async Task Given_NumbersOfAnotherYear_When_GettingNextNumber_Then_OtherYearIsIgnored()
    {
        var current = CreateTestPatient(patientNumber: "PAT-2025-00002");
        var previous = CreateTestPatient(patientNumber: "PAT-2024-00009");
        await _context.Patients.AddRangeAsync(current, previous);
        await _context.SaveChangesAsync();

        var result = await _repository.GetNextPatientNumberInYearAsync(2025);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(3);
    }

    /// <summary>AN-01 (D19) : au-delà de 99 999, le suffixe compte 6 chiffres ; le plus grand numéro est pris par longueur puis par valeur, pas par ordre lexicographique.</summary>
    [Fact]
    public async Task Given_SixDigitSuffix_When_GettingNextNumber_Then_ReturnsNumberAfterNumericHighest()
    {
        var five = CreateTestPatient(patientNumber: "PAT-2025-99999");
        var six = CreateTestPatient(patientNumber: "PAT-2025-100000");
        await _context.Patients.AddRangeAsync(five, six);
        await _context.SaveChangesAsync();

        var result = await _repository.GetNextPatientNumberInYearAsync(2025);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(100001);
    }

    [Fact]
    public async Task Given_NonNumericSuffix_When_GettingNextNumber_Then_ReturnsInternalFailure()
    {
        var odd = CreateTestPatient(patientNumber: "PAT-2025-ABCDE");
        await _context.Patients.AddAsync(odd);
        await _context.SaveChangesAsync();

        var result = await _repository.GetNextPatientNumberInYearAsync(2025);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Internal);
    }

    [Fact]
    public async Task GivenPatient_WhenAdding_ThenPatientIsPersisted()
    {
        var patient = CreateTestPatient(patientNumber: "PAT-2025-00099");

        var result = await _repository.AddAsync(patient);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(patient);
        var saved = await _context.Patients.FindAsync(patient.Id);
        saved.ShouldNotBeNull();
    }

    [Fact]
    public async Task GivenExistingPatient_WhenUpdating_ThenPatientIsUpdated()
    {
        var patient = CreateTestPatient(patientNumber: "PAT-2025-00001", firstName: "Jane");
        await _context.Patients.AddAsync(patient);
        await _context.SaveChangesAsync();

        patient.Update("Janet", "Doe", patient.DateOfBirth, null, null);
        var result = await _repository.UpdateAsync(patient);

        result.IsSuccess.ShouldBeTrue();
        await _context.SaveChangesAsync(); // repository no longer saves; handler calls IUnitOfWork.SaveChangesAsync
        _context.ChangeTracker.Clear();
        var updated = await _context.Patients.FindAsync(patient.Id);
        updated.ShouldNotBeNull();
        updated!.FirstName.ShouldBe("Janet");
    }

    [Fact]
    public async Task GivenExistingPatient_WhenDeleting_ThenPatientIsSoftDeleted()
    {
        var patient = CreateTestPatient(patientNumber: "PAT-2025-00001");
        await _context.Patients.AddAsync(patient);
        await _context.SaveChangesAsync();

        var result = await _repository.DeleteAsync(patient);

        result.IsSuccess.ShouldBeTrue();
        await _context.SaveChangesAsync(); // repository no longer saves; handler calls IUnitOfWork.SaveChangesAsync
        var deleted = await _context.Patients.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.Id == patient.Id);
        deleted.ShouldNotBeNull();
        deleted!.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task GivenExistingPatientNumber_WhenCheckingExists_ThenReturnsTrue()
    {
        var patient = CreateTestPatient(patientNumber: "PAT-2025-00001");
        await _context.Patients.AddAsync(patient);
        await _context.SaveChangesAsync();

        var result = await _repository.ExistsByPatientNumberAsync("PAT-2025-00001");

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenExcludePatientId_WhenCheckingExists_ThenExcludesThatPatient()
    {
        var patient = CreateTestPatient(patientNumber: "PAT-2025-00001");
        await _context.Patients.AddAsync(patient);
        await _context.SaveChangesAsync();

        var result = await _repository.ExistsByPatientNumberAsync("PAT-2025-00001", excludePatientId: patient.Id);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeFalse();
    }

    [Fact]
    public async Task GivenNonExistentPatientNumber_WhenCheckingExists_ThenReturnsFalse()
    {
        var result = await _repository.ExistsByPatientNumberAsync("PAT-2025-99999");

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeFalse();
    }

    private static PatientAggregate CreateTestPatient(
        string firstName = "Jane",
        string lastName = "Doe",
        string patientNumber = "PAT-2025-00001",
        string? email = null)
    {
        var result = PatientAggregate.Create(
            firstName,
            lastName,
            new DateOnly(1990, 5, 15),
            patientNumber,
            email,
            null);
        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}
