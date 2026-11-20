using Healthy.MedicalRecords.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shouldly;
using MedicalRecordAggregate = Healthy.MedicalRecords.Domain.Aggregates.MedicalRecord;

namespace Healthy.MedicalRecords.Infrastructure.Tests.Persistence.Configurations;

public class MedicalRecordConfigurationTests
{
    [Fact]
    public void GivenModelBuilder_WhenApplyingConfiguration_ThenTableNameIsSet()
    {
        var options = new DbContextOptionsBuilder<MedicalRecordDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        using var context = new MedicalRecordDbContext(options);
        context.Database.EnsureCreated();

        var entityType = context.Model.FindEntityType(typeof(MedicalRecordAggregate));
        entityType.ShouldNotBeNull();
        entityType!.GetTableName().ShouldBe("MedicalRecords");
    }

    [Fact]
    public void Given_ModelBuilder_When_ApplyingConfiguration_Then_RegistrationUniqueIndexIsFilteredOnRecordType()
    {
        var options = new DbContextOptionsBuilder<MedicalRecordDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        using var context = new MedicalRecordDbContext(options);

        var entityType = context.Model.FindEntityType(typeof(MedicalRecordAggregate))!;
        var index = entityType.GetIndexes().Single(i => i.GetDatabaseName() == "IX_MedicalRecords_PatientId_Registration_Unique");
        index.IsUnique.ShouldBeTrue();
        index.GetFilter().ShouldBe("\"RecordType\" = 'Registration'");
        index.Properties.Select(p => p.Name).ShouldBe(["PatientId"]);

        // L'index non unique existant sur PatientId ne doit pas être fusionné avec l'index d'unicité.
        var plain = entityType.GetIndexes().Single(i => i.GetDatabaseName() == "IX_MedicalRecords_PatientId");
        plain.IsUnique.ShouldBeFalse();
        plain.GetFilter().ShouldBeNull();
    }

    [Fact]
    public void GivenModelBuilder_WhenApplyingConfiguration_ThenQueryFilterIsApplied()
    {
        var options = new DbContextOptionsBuilder<MedicalRecordDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        using var context = new MedicalRecordDbContext(options);
        context.Database.EnsureCreated();

        var entityType = context.Model.FindEntityType(typeof(MedicalRecordAggregate));
        entityType.ShouldNotBeNull();
        entityType!.GetDeclaredQueryFilters().ShouldNotBeEmpty();
    }
}
