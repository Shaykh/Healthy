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
