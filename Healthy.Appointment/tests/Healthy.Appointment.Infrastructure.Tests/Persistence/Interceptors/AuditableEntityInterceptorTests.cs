using Healthy.Appointment.Domain.ValueObjects;
using Healthy.Appointment.Infrastructure.Persistence;
using Healthy.Appointment.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shouldly;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Infrastructure.Tests.Persistence.Interceptors;

/// <summary>
/// Unit tests for AuditableEntityInterceptor.
/// </summary>
public class AuditableEntityInterceptorTests : IDisposable
{
    private readonly AppointmentDbContext _context;
    private readonly AuditableEntityInterceptor _interceptor;

    public AuditableEntityInterceptorTests()
    {
        var options = new DbContextOptionsBuilder<AppointmentDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _context = new AppointmentDbContext(options);
        _interceptor = new AuditableEntityInterceptor();

        // Ensure database is created
        _context.Database.EnsureCreated();
    }

    [Fact]
    public async Task GivenNewEntity_WhenSaving_ThenSetsCreatedAt()
    {
        // Arrange
        var appointment = CreateTestAppointment();
        _context.Appointments.Add(appointment);

        // Act
        await _context.SaveChangesAsync();

        // Assert
        appointment.CreatedAt.ShouldNotBe(default);
        appointment.CreatedAt.ShouldBeLessThanOrEqualTo(DateTime.UtcNow);
    }

    [Fact]
    public async Task GivenNewEntity_WhenSaving_ThenSetsUpdatedAt()
    {
        // Arrange
        var appointment = CreateTestAppointment();
        _context.Appointments.Add(appointment);

        // Act
        await _context.SaveChangesAsync();

        // Assert
        appointment.UpdatedAt.ShouldNotBe(default);
        appointment.UpdatedAt.ShouldBeLessThanOrEqualTo(DateTime.UtcNow);
    }

    [Fact]
    public async Task GivenModifiedEntity_WhenSaving_ThenUpdatesUpdatedAt()
    {
        // Arrange
        var appointment = CreateTestAppointment();
        _context.Appointments.Add(appointment);
        await _context.SaveChangesAsync();

        var originalUpdatedAt = appointment.UpdatedAt;
        await Task.Delay(10); // Small delay to ensure time difference

        // Modify entity
        appointment.UpdateNotes("Updated notes");

        // Act
        await _context.SaveChangesAsync();

        // Assert
        appointment.UpdatedAt.ShouldBeGreaterThan(originalUpdatedAt);
    }

    [Fact]
    public async Task GivenSoftDeletedEntity_WhenSaving_ThenSkipsAuditUpdate()
    {
        // Arrange
        var appointment = CreateTestAppointment();
        _context.Appointments.Add(appointment);
        await _context.SaveChangesAsync();

        var originalUpdatedAt = appointment.UpdatedAt;
        await Task.Delay(10);

        // Soft delete - this sets both DeletedAt and UpdatedAt
        appointment.Delete();
        var updatedAtAfterDelete = appointment.UpdatedAt; // Store the value set by Delete()

        // Mark entity as modified so SaveChanges will process it
        _context.Entry(appointment).State = EntityState.Modified;

        // Add a small delay to ensure time difference if interceptor were to update it
        await Task.Delay(10);

        // Act
        await _context.SaveChangesAsync();

        // Assert
        // Soft-deleted entities should not have their UpdatedAt changed by the interceptor
        // The interceptor checks DeletedAt.HasValue before updating, so it should skip
        // UpdatedAt should remain as set by Delete() method, not updated by interceptor
        appointment.UpdatedAt.ShouldBe(updatedAtAfterDelete);
        appointment.DeletedAt.ShouldNotBeNull(); // Verify it was soft deleted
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
