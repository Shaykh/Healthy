using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Appointment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shouldly;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Infrastructure.Tests.Persistence;

/// <summary>
/// Tests unitaires de <c>AppointmentDbContext</c>.
/// </summary>
public class AppointmentDbContextTests : IDisposable
{
    private readonly AppointmentDbContext _context;

    public AppointmentDbContextTests()
    {
        var options = new DbContextOptionsBuilder<AppointmentDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _context = new AppointmentDbContext(options);
        _context.Database.EnsureCreated();
    }

    [Fact]
    public void GivenDbContext_WhenCreated_ThenAppointmentsDbSetIsAvailable()
    {
        // Arrange & Act
        var appointments = _context.Appointments;

        // Assert
        appointments.ShouldNotBeNull();
    }

    [Fact]
    public async Task GivenAppointment_WhenSaving_ThenAppointmentIsPersisted()
    {
        // Arrange
        var appointment = CreateTestAppointment();

        // Act
        _context.Appointments.Add(appointment);
        await _context.SaveChangesAsync();

        // Assert
        var savedAppointment = await _context.Appointments.FindAsync(appointment.Id);
        savedAppointment.ShouldNotBeNull();
        savedAppointment.Id.ShouldBe(appointment.Id);
    }

    [Fact]
    public async Task GivenSoftDeletedAppointment_WhenQuerying_ThenAppointmentIsExcluded()
    {
        // Arrange
        var appointment = CreateTestAppointment();
        _context.Appointments.Add(appointment);
        await _context.SaveChangesAsync();

        // Soft delete
        appointment.Delete();
        _context.Appointments.Update(appointment);
        await _context.SaveChangesAsync();

        // Act
        var queryResult = await _context.Appointments
            .FirstOrDefaultAsync(a => a.Id == appointment.Id);

        // Assert
        // Query filter should exclude soft-deleted entities
        queryResult.ShouldBeNull();
    }

    [Fact]
    public async Task GivenSoftDeletedAppointment_WhenQueryingWithIgnoreQueryFilters_ThenAppointmentIsIncluded()
    {
        // Arrange
        var appointment = CreateTestAppointment();
        _context.Appointments.Add(appointment);
        await _context.SaveChangesAsync();

        // Soft delete
        appointment.Delete();
        _context.Appointments.Update(appointment);
        await _context.SaveChangesAsync();

        // Act
        var queryResult = await _context.Appointments
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.Id == appointment.Id);

        // Assert
        queryResult.ShouldNotBeNull();
        queryResult.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public void GivenDbContext_WhenModelIsCreated_ThenConfigurationIsApplied()
    {
        // Arrange & Act
        var model = _context.Model;
        var entityType = model.FindEntityType(typeof(AppointmentAggregate));

        // Assert
        entityType.ShouldNotBeNull();
        entityType.GetTableName().ShouldBe("Appointments");

        // Verify primary key
        var primaryKey = entityType.FindPrimaryKey();
        primaryKey.ShouldNotBeNull();
        primaryKey.Properties.ShouldContain(p => p.Name == "Id");
    }

    [Fact]
    public void GivenDbContext_WhenModelIsCreated_ThenOwnedEntitiesAreConfigured()
    {
        // Arrange & Act
        var model = _context.Model;
        var entityType = model.FindEntityType(typeof(AppointmentAggregate));

        // Assert
        entityType.ShouldNotBeNull();

        // Verify owned entities exist
        var patientIdNavigation = entityType.FindNavigation("PatientId");
        patientIdNavigation.ShouldNotBeNull();

        var staffIdNavigation = entityType.FindNavigation("StaffId");
        staffIdNavigation.ShouldNotBeNull();

        var appointmentTimeNavigation = entityType.FindNavigation("AppointmentTime");
        appointmentTimeNavigation.ShouldNotBeNull();
    }

    [Fact]
    public void GivenDbContext_WhenModelIsCreated_ThenIndexesAreConfigured()
    {
        // Arrange & Act
        var model = _context.Model;
        var entityType = model.FindEntityType(typeof(AppointmentAggregate));

        // Assert
        entityType.ShouldNotBeNull();

        // Verify indexes exist (at least the Code unique index)
        var indexes = entityType.GetIndexes();
        indexes.ShouldNotBeEmpty();

        // Verify Code unique index
        var codeIndex = indexes.FirstOrDefault(i =>
            i.Properties.Any(p => p.Name == "Code") && i.IsUnique);
        codeIndex.ShouldNotBeNull();
    }

    private static AppointmentAggregate CreateTestAppointment()
    {
        var id = Guid.NewGuid();
        var patientId = PatientId.CreateNew();
        var staffId = StaffId.CreateNew();
        var startTime = DateTime.UtcNow.AddDays(1);
        var endTime = startTime.AddHours(1);
        var appointmentTime = AppointmentTime.Create(startTime, endTime).Value;
        var code = AppointmentAggregate.GenerateCode("TEST", 1, startTime);

        // Use reflection to access private constructor
        var constructor = typeof(AppointmentAggregate).GetConstructors(
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .First(c => c.GetParameters().Length == 6);

        return (AppointmentAggregate)constructor.Invoke(
        [
            id,
            patientId,
            staffId,
            appointmentTime,
            code,
            null!
        ]);
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}
