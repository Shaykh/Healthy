using Healthy.Staff.Domain;
using Healthy.Staff.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shouldly;
using StaffAggregate = Healthy.Staff.Domain.Aggregates.Staff;

namespace Healthy.Staff.Infrastructure.Tests.Persistence;

public class StaffDbContextTests : IDisposable
{
    private readonly StaffDbContext _context;

    public StaffDbContextTests()
    {
        var options = new DbContextOptionsBuilder<StaffDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _context = new StaffDbContext(options);
        _context.Database.EnsureCreated();
    }

    [Fact]
    public void Staff_DbSet_IsAvailable()
    {
        _context.Staff.ShouldNotBeNull();
    }

    [Fact]
    public async Task GivenStaff_WhenAdded_ThenCanBeQueried()
    {
        var staff = StaffAggregate.Create("John", "Doe", "EMP-2025-00001", StaffType.Medical, "Doctor", "Emergency", null);
        staff.IsSuccess.ShouldBeTrue();
        await _context.Staff.AddAsync(staff.Value);
        await _context.SaveChangesAsync();

        var found = await _context.Staff.FirstOrDefaultAsync(s => s.EmployeeNumber == "EMP-2025-00001");
        found.ShouldNotBeNull();
        found!.FirstName.ShouldBe("John");
    }

    [Fact]
    public async Task GivenSoftDeletedStaff_WhenQuerying_ThenExcludedByDefault()
    {
        var staff = StaffAggregate.Create("Jane", "Smith", "EMP-2025-00002", StaffType.Medical, "Nurse", "ER", null);
        staff.IsSuccess.ShouldBeTrue();
        var entity = staff.Value;
        await _context.Staff.AddAsync(entity);
        await _context.SaveChangesAsync();

        entity.Delete();
        _context.Staff.Update(entity);
        await _context.SaveChangesAsync();

        var found = await _context.Staff.FirstOrDefaultAsync(s => s.Id == entity.Id);
        found.ShouldBeNull();
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}
