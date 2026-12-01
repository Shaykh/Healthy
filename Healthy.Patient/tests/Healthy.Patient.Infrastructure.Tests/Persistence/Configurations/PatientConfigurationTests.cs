using Healthy.Patient.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shouldly;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Infrastructure.Tests.Persistence.Configurations;

/// <summary>
/// Tests unitaires de <c>PatientConfiguration</c>.
/// </summary>
public class PatientConfigurationTests
{
    [Fact]
    public void GivenModelBuilder_WhenApplyingConfiguration_ThenTableNameIsSet()
    {
        var options = new DbContextOptionsBuilder<PatientDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        using var context = new PatientDbContext(options);
        context.Database.EnsureCreated();

        var model = context.Model;
        var entityType = model.FindEntityType(typeof(PatientAggregate));

        entityType.ShouldNotBeNull();
        entityType!.GetTableName().ShouldBe("Patients");
    }

    [Fact]
    public void GivenModelBuilder_WhenApplyingConfiguration_ThenPrimaryKeyIsConfigured()
    {
        var options = new DbContextOptionsBuilder<PatientDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        using var context = new PatientDbContext(options);
        context.Database.EnsureCreated();

        var model = context.Model;
        var entityType = model.FindEntityType(typeof(PatientAggregate));

        entityType.ShouldNotBeNull();
        var primaryKey = entityType!.FindPrimaryKey();
        primaryKey.ShouldNotBeNull();
        primaryKey!.Properties.Count.ShouldBe(1);
        primaryKey.Properties[0].Name.ShouldBe("Id");
    }

    [Fact]
    public void GivenModelBuilder_WhenApplyingConfiguration_ThenQueryFilterIsApplied()
    {
        var options = new DbContextOptionsBuilder<PatientDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        using var context = new PatientDbContext(options);
        context.Database.EnsureCreated();

        var model = context.Model;
        var entityType = model.FindEntityType(typeof(PatientAggregate));

        entityType.ShouldNotBeNull();
        var queryFilters = entityType!.GetDeclaredQueryFilters();
        queryFilters.ShouldNotBeEmpty();
    }

    [Fact]
    public void GivenModelBuilder_WhenApplyingConfiguration_ThenIndexesAreConfigured()
    {
        var options = new DbContextOptionsBuilder<PatientDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        using var context = new PatientDbContext(options);
        context.Database.EnsureCreated();

        var model = context.Model;
        var entityType = model.FindEntityType(typeof(PatientAggregate));

        entityType.ShouldNotBeNull();
        var indexes = entityType!.GetIndexes().ToList();

        var patientNumberIndex = indexes.FirstOrDefault(i =>
            i.Properties.Any(p => p.Name == "PatientNumber") && i.IsUnique);
        patientNumberIndex.ShouldNotBeNull();
        patientNumberIndex!.GetDatabaseName().ShouldBe("IX_Patients_PatientNumber");

        var nameIndex = indexes.FirstOrDefault(i =>
            i.Properties.Any(p => p.Name == "LastName") && i.Properties.Any(p => p.Name == "FirstName"));
        nameIndex.ShouldNotBeNull();
    }

    [Fact]
    public void GivenModelBuilder_WhenApplyingConfiguration_ThenPropertiesAreConfigured()
    {
        var options = new DbContextOptionsBuilder<PatientDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        using var context = new PatientDbContext(options);
        context.Database.EnsureCreated();

        var model = context.Model;
        var entityType = model.FindEntityType(typeof(PatientAggregate));

        entityType.ShouldNotBeNull();

        var patientNumberProperty = entityType!.FindProperty("PatientNumber");
        patientNumberProperty.ShouldNotBeNull();
        patientNumberProperty.GetMaxLength().ShouldBe(50);
        patientNumberProperty.IsNullable.ShouldBeFalse();

        var firstNameProperty = entityType.FindProperty("FirstName");
        firstNameProperty.ShouldNotBeNull();
        firstNameProperty.GetMaxLength().ShouldBe(100);

        var emailProperty = entityType.FindProperty("Email");
        emailProperty.ShouldNotBeNull();
        emailProperty.GetMaxLength().ShouldBe(255);
        emailProperty.IsNullable.ShouldBeTrue();

        var deletedAtProperty = entityType.FindProperty("DeletedAt");
        deletedAtProperty.ShouldNotBeNull();
        deletedAtProperty.IsNullable.ShouldBeTrue();
    }
}
