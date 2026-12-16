using Healthy.Patient.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shouldly;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Infrastructure.Tests.Persistence;

/// <summary>
/// Tests unitaires de <c>PatientDbContext</c>.
/// </summary>
public class PatientDbContextTests : IDisposable
{
    private readonly PatientDbContext _context;

    public PatientDbContextTests()
    {
        var options = new DbContextOptionsBuilder<PatientDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _context = new PatientDbContext(options);
        _context.Database.EnsureCreated();
    }

    [Fact]
    public void GivenDbContext_WhenCreated_ThenPatientsDbSetIsAvailable()
    {
        var patients = _context.Patients;
        patients.ShouldNotBeNull();
    }

    [Fact]
    public async Task GivenPatient_WhenSaving_ThenPatientIsPersisted()
    {
        var patient = CreateTestPatient();

        _context.Patients.Add(patient);
        await _context.SaveChangesAsync();

        var savedPatient = await _context.Patients.FindAsync(patient.Id);
        savedPatient.ShouldNotBeNull();
        savedPatient!.Id.ShouldBe(patient.Id);
        savedPatient.PatientNumber.ShouldBe(patient.PatientNumber);
    }

    [Fact]
    public async Task GivenSoftDeletedPatient_WhenQuerying_ThenPatientIsExcluded()
    {
        var patient = CreateTestPatient();
        _context.Patients.Add(patient);
        await _context.SaveChangesAsync();

        patient.Delete();
        _context.Patients.Update(patient);
        await _context.SaveChangesAsync();

        var queryResult = await _context.Patients
            .FirstOrDefaultAsync(p => p.Id == patient.Id);

        queryResult.ShouldBeNull();
    }

    [Fact]
    public async Task GivenSoftDeletedPatient_WhenQueryingWithIgnoreQueryFilters_ThenPatientIsIncluded()
    {
        var patient = CreateTestPatient();
        _context.Patients.Add(patient);
        await _context.SaveChangesAsync();

        patient.Delete();
        _context.Patients.Update(patient);
        await _context.SaveChangesAsync();

        var queryResult = await _context.Patients
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.Id == patient.Id);

        queryResult.ShouldNotBeNull();
        queryResult!.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public void GivenDbContext_WhenModelIsCreated_ThenConfigurationIsApplied()
    {
        var model = _context.Model;
        var entityType = model.FindEntityType(typeof(PatientAggregate));

        entityType.ShouldNotBeNull();
        entityType!.GetTableName().ShouldBe("Patients");

        var primaryKey = entityType.FindPrimaryKey();
        primaryKey.ShouldNotBeNull();
        primaryKey!.Properties.ShouldContain(p => p.Name == "Id");
    }

    [Fact]
    public void GivenDbContext_WhenModelIsCreated_ThenIndexesAreConfigured()
    {
        var model = _context.Model;
        var entityType = model.FindEntityType(typeof(PatientAggregate));

        entityType.ShouldNotBeNull();
        var indexes = entityType!.GetIndexes();
        indexes.ShouldNotBeEmpty();

        var patientNumberIndex = indexes.FirstOrDefault(i =>
            i.Properties.Any(p => p.Name == "PatientNumber") && i.IsUnique);
        patientNumberIndex.ShouldNotBeNull();
    }

    [Fact]
    public void Given_Model_When_InspectingThePhoneIndex_Then_AccountsPendingDeletionOccupyTheirNumber()
    {
        var phoneIndex = _context.Model.FindEntityType(typeof(PatientAggregate))!.GetIndexes().Single(i => i.GetDatabaseName() == "IX_Patients_PhoneNumber_ActiveAccounts");

        phoneIndex.IsUnique.ShouldBeTrue();
        phoneIndex.GetFilter().ShouldNotBeNull().ShouldContain("<> 'Deleted'");
        phoneIndex.GetFilter()!.ShouldNotContain("= 'Active'");
    }

    [Fact]
    public void Given_PhoneMigration_When_ReadingTheFunction_Then_ItCoversAllNonDeletedAccounts()
    {
        Healthy.Patient.Infrastructure.Migrations.PhoneUniqueIncludesPendingDeletion.FindOccupiedSql.ShouldContain("p.\"Status\" <> 'Deleted'");
        Healthy.Patient.Infrastructure.Migrations.PhoneUniqueIncludesPendingDeletion.FindOccupiedSql.ShouldContain("SECURITY DEFINER SET search_path = public, pg_temp");
        Healthy.Patient.Infrastructure.Migrations.PhoneUniqueIncludesPendingDeletion.FindActiveOnlySql.ShouldContain("= 'Active'");
    }

    [Fact]
    public void Given_GuardianMigration_When_ReadingTheSql_Then_FunctionsAreBoundedAndDownIsSymmetric()
    {
        var up = Healthy.Patient.Infrastructure.Migrations.GuardianCandidateActiveOnly.UpSql;
        var down = Healthy.Patient.Infrastructure.Migrations.GuardianCandidateActiveOnly.DownSql;

        up.ShouldContain("p.\"Status\" = 'Active'");
        up.ShouldContain("p.\"Status\" = 'DeletionPending'");
        up.Split("SECURITY DEFINER SET search_path = public, pg_temp").Length.ShouldBe(3, "both functions pin the search_path");
        up.ShouldContain("REVOKE ALL ON FUNCTION patient_find_guardian_candidate_by_phone(text) FROM PUBLIC");
        up.ShouldContain("REVOKE ALL ON FUNCTION patient_is_co_guardian_pending_deletion(uuid) FROM PUBLIC");
        up.ShouldContain("TO healthy_app");
        down.ShouldContain("DROP FUNCTION IF EXISTS patient_find_guardian_candidate_by_phone(text)");
        down.ShouldContain("DROP FUNCTION IF EXISTS patient_is_co_guardian_pending_deletion(uuid)");
    }

    private static PatientAggregate CreateTestPatient()
    {
        var result = PatientAggregate.Create(
            "Jane",
            "Doe",
            new DateOnly(1990, 5, 15),
            "PAT-2025-00001",
            "jane@example.com",
            null);
        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}
