using Healthy.Appointment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shouldly;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Infrastructure.Tests.Persistence.Configurations;

/// <summary>
/// Unit tests for AppointmentConfiguration.
/// </summary>
public class AppointmentConfigurationTests
{
    [Fact]
    public void GivenModelBuilder_WhenApplyingConfiguration_ThenTableNameIsSet()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<AppointmentDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        using var context = new AppointmentDbContext(options);
        context.Database.EnsureCreated();

        // Act
        var model = context.Model;
        var entityType = model.FindEntityType(typeof(AppointmentAggregate));

        // Assert
        entityType.ShouldNotBeNull();
        entityType.GetTableName().ShouldBe("Appointments");
    }

    [Fact]
    public void GivenModelBuilder_WhenApplyingConfiguration_ThenPrimaryKeyIsConfigured()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<AppointmentDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        using var context = new AppointmentDbContext(options);
        context.Database.EnsureCreated();

        // Act
        var model = context.Model;
        var entityType = model.FindEntityType(typeof(AppointmentAggregate));

        // Assert
        entityType.ShouldNotBeNull();
        var primaryKey = entityType.FindPrimaryKey();
        primaryKey.ShouldNotBeNull();
        primaryKey.Properties.Count.ShouldBe(1);
        primaryKey.Properties[0].Name.ShouldBe("Id");
    }

    [Fact]
    public void GivenModelBuilder_WhenApplyingConfiguration_ThenOwnedEntitiesAreConfigured()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<AppointmentDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        using var context = new AppointmentDbContext(options);
        context.Database.EnsureCreated();

        // Act
        var model = context.Model;
        var entityType = model.FindEntityType(typeof(AppointmentAggregate));

        // Assert
        entityType.ShouldNotBeNull();

        // Verify owned entities
        var patientIdNavigation = entityType.FindNavigation("PatientId");
        patientIdNavigation.ShouldNotBeNull();
        patientIdNavigation.ForeignKey.IsOwnership.ShouldBeTrue();

        var staffIdNavigation = entityType.FindNavigation("StaffId");
        staffIdNavigation.ShouldNotBeNull();
        staffIdNavigation.ForeignKey.IsOwnership.ShouldBeTrue();

        var appointmentTimeNavigation = entityType.FindNavigation("AppointmentTime");
        appointmentTimeNavigation.ShouldNotBeNull();
        appointmentTimeNavigation.ForeignKey.IsOwnership.ShouldBeTrue();
    }

    [Fact]
    public void GivenModelBuilder_WhenApplyingConfiguration_ThenQueryFilterIsApplied()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<AppointmentDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        using var context = new AppointmentDbContext(options);
        context.Database.EnsureCreated();

        // Act
        var model = context.Model;
        var entityType = model.FindEntityType(typeof(AppointmentAggregate));

        // Assert
        entityType.ShouldNotBeNull();
        var queryFilter = entityType.GetQueryFilter();
        queryFilter.ShouldNotBeNull(); // Query filter should be configured
    }

    [Fact]
    public void GivenModelBuilder_WhenApplyingConfiguration_ThenIndexesAreConfigured()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<AppointmentDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        using var context = new AppointmentDbContext(options);
        context.Database.EnsureCreated();

        // Act
        var model = context.Model;
        var entityType = model.FindEntityType(typeof(AppointmentAggregate));

        // Assert
        entityType.ShouldNotBeNull();
        var indexes = entityType.GetIndexes().ToList();

        // Verify Code unique index
        var codeIndex = indexes.FirstOrDefault(i =>
            i.Properties.Any(p => p.Name == "Code") && i.IsUnique);
        codeIndex.ShouldNotBeNull();
        codeIndex.GetDatabaseName().ShouldBe("IX_Appointments_Code");
    }

    [Fact]
    public void GivenModelBuilder_WhenApplyingConfiguration_ThenPropertiesAreConfigured()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<AppointmentDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        using var context = new AppointmentDbContext(options);
        context.Database.EnsureCreated();

        // Act
        var model = context.Model;
        var entityType = model.FindEntityType(typeof(AppointmentAggregate));

        // Assert
        entityType.ShouldNotBeNull();

        // Verify Code property
        var codeProperty = entityType.FindProperty("Code");
        codeProperty.ShouldNotBeNull();
        codeProperty.GetMaxLength().ShouldBe(50);
        codeProperty.IsNullable.ShouldBeFalse();

        // Verify Notes property
        var notesProperty = entityType.FindProperty("Notes");
        notesProperty.ShouldNotBeNull();
        notesProperty.GetMaxLength().ShouldBe(1000);
        notesProperty.IsNullable.ShouldBeTrue();

        // Verify audit properties
        var createdAtProperty = entityType.FindProperty("CreatedAt");
        createdAtProperty.ShouldNotBeNull();
        createdAtProperty.IsNullable.ShouldBeFalse();

        var deletedAtProperty = entityType.FindProperty("DeletedAt");
        deletedAtProperty.ShouldNotBeNull();
        deletedAtProperty.IsNullable.ShouldBeTrue();
    }
}
