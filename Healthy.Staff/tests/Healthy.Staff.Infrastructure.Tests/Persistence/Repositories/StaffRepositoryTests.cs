using Healthy.Shared.Domain.Common;
using Healthy.Staff.Domain;
using Healthy.Staff.Infrastructure.Persistence;
using Healthy.Staff.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Shouldly;
using StaffAggregate = Healthy.Staff.Domain.Aggregates.Staff;

namespace Healthy.Staff.Infrastructure.Tests.Persistence.Repositories;

public class StaffRepositoryTests : IDisposable
{
    private readonly StaffDbContext _context;
    private readonly StaffRepository _repository;

    public StaffRepositoryTests()
    {
        var options = new DbContextOptionsBuilder<StaffDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _context = new StaffDbContext(options);
        _repository = new StaffRepository(_context);
        _context.Database.EnsureCreated();
    }

    [Fact]
    public async Task GivenExistingStaff_WhenGettingById_ThenReturnsStaff()
    {
        var staff = CreateTestStaff();
        await _context.Staff.AddAsync(staff);
        await _context.SaveChangesAsync();

        var result = await _repository.GetByIdAsync(staff.Id);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.Id.ShouldBe(staff.Id);
        result.Value.EmployeeNumber.ShouldBe(staff.EmployeeNumber);
    }

    [Fact]
    public async Task GivenNonExistentId_WhenGettingById_ThenReturnsNotFound()
    {
        var result = await _repository.GetByIdAsync(Guid.NewGuid());
        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.NotFound);
    }

    [Fact]
    public async Task GivenStaff_WhenAdding_ThenStaffIsPersisted()
    {
        var staff = CreateTestStaff();
        var result = await _repository.AddAsync(staff);
        result.IsSuccess.ShouldBeTrue();
        (await _context.Staff.FindAsync(staff.Id)).ShouldNotBeNull();
    }

    [Fact]
    public async Task GivenExistingStaff_WhenDeleting_ThenStaffIsSoftDeleted()
    {
        var staff = CreateTestStaff();
        await _context.Staff.AddAsync(staff);
        await _context.SaveChangesAsync();

        await _repository.DeleteAsync(staff);

        var deleted = await _context.Staff.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.Id == staff.Id);
        deleted.ShouldNotBeNull();
        deleted!.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task GivenStaffWithRole_WhenGettingWithRoleFilter_ThenReturnsMatching()
    {
        var s1 = CreateTestStaff(role: "Doctor");
        var s2 = CreateTestStaff(employeeNumber: "EMP-2025-00002", role: "Nurse");
        await _context.Staff.AddRangeAsync(s1, s2);
        await _context.SaveChangesAsync();

        var result = await _repository.GetAsync(role: "Doctor", page: 1, pageSize: 20);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Count().ShouldBe(1);
        result.Value.Single().Role.ShouldBe("Doctor");
    }

    [Fact]
    public async Task GivenStaffWithStaffType_WhenGettingWithStaffTypeFilter_ThenReturnsMatching()
    {
        var s1 = CreateTestStaff(role: "Doctor", staffType: StaffType.Medical);
        var s2 = CreateTestStaff(employeeNumber: "EMP-2025-00002", role: "Receptionist", staffType: StaffType.NonMedical);
        await _context.Staff.AddRangeAsync(s1, s2);
        await _context.SaveChangesAsync();

        var result = await _repository.GetAsync(staffType: StaffType.Medical, page: 1, pageSize: 20);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Count().ShouldBe(1);
        result.Value.Single().StaffType.ShouldBe(StaffType.Medical);
    }

    [Fact]
    public async Task GivenSearchTerm_WhenGetting_ThenReturnsMatchingByFirstNameOrLastNameOrDepartment()
    {
        var s1 = CreateTestStaff();
        var s2 = CreateTestStaff(employeeNumber: "EMP-2025-00002", role: "Nurse");
        await _context.Staff.AddRangeAsync(s1, s2);
        await _context.SaveChangesAsync();

        var result = await _repository.GetAsync(search: "Doe", page: 1, pageSize: 20);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Count().ShouldBe(2);
        result.Value.ShouldAllBe(s => s.LastName.Contains("Doe", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task GivenStaffInDb_WhenGettingTotalCount_ThenReturnsCount()
    {
        var s1 = CreateTestStaff();
        var s2 = CreateTestStaff(employeeNumber: "EMP-2025-00002", role: "Nurse");
        await _context.Staff.AddRangeAsync(s1, s2);
        await _context.SaveChangesAsync();

        var result = await _repository.GetTotalCountAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(2);
    }

    [Fact]
    public async Task GivenStaffInYear_WhenGettingNextEmployeeNumber_ThenReturnsNextSequence()
    {
        var staff = CreateTestStaff(employeeNumber: "EMP-2025-00001");
        await _context.Staff.AddAsync(staff);
        await _context.SaveChangesAsync();

        var result = await _repository.GetNextEmployeeNumberInYearAsync(2025);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(2);
    }

    /// <summary>AN-01 (D19) : le numéro suivant tient compte des lignes supprimées logiquement (l'index unique les couvre).</summary>
    [Fact]
    public async Task Given_SoftDeletedNumberInYear_When_GettingNextNumber_Then_ReturnsNumberAfterHighestIncludingDeleted()
    {
        var first = CreateTestStaff(employeeNumber: "EMP-2025-00001");
        var second = CreateTestStaff(employeeNumber: "EMP-2025-00002");
        await _context.Staff.AddRangeAsync(first, second);
        await _context.SaveChangesAsync();
        await _repository.DeleteAsync(second);
        await _context.SaveChangesAsync();

        var result = await _repository.GetNextEmployeeNumberInYearAsync(2025);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(3);
    }

    [Fact]
    public async Task Given_HighestNumberSoftDeletedWithGap_When_GettingNextNumber_Then_ReturnsNumberAfterHighest()
    {
        var first = CreateTestStaff(employeeNumber: "EMP-2025-00001");
        var third = CreateTestStaff(employeeNumber: "EMP-2025-00003");
        await _context.Staff.AddRangeAsync(first, third);
        await _context.SaveChangesAsync();
        await _repository.DeleteAsync(third);
        await _context.SaveChangesAsync();

        var result = await _repository.GetNextEmployeeNumberInYearAsync(2025);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(4);
    }

    [Fact]
    public async Task Given_NumbersOfAnotherYear_When_GettingNextNumber_Then_OtherYearIsIgnored()
    {
        var current = CreateTestStaff(employeeNumber: "EMP-2025-00002");
        var previous = CreateTestStaff(employeeNumber: "EMP-2024-00009");
        await _context.Staff.AddRangeAsync(current, previous);
        await _context.SaveChangesAsync();

        var result = await _repository.GetNextEmployeeNumberInYearAsync(2025);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(3);
    }

    /// <summary>AN-01 (D19) : au-delà de 99 999, le suffixe compte 6 chiffres ; le plus grand numéro est pris par longueur puis par valeur, pas par ordre lexicographique.</summary>
    [Fact]
    public async Task Given_SixDigitSuffix_When_GettingNextNumber_Then_ReturnsNumberAfterNumericHighest()
    {
        var five = CreateTestStaff(employeeNumber: "EMP-2025-99999");
        var six = CreateTestStaff(employeeNumber: "EMP-2025-100000");
        await _context.Staff.AddRangeAsync(five, six);
        await _context.SaveChangesAsync();

        var result = await _repository.GetNextEmployeeNumberInYearAsync(2025);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(100001);
    }

    [Fact]
    public async Task Given_NonNumericSuffix_When_GettingNextNumber_Then_ReturnsInternalFailure()
    {
        var odd = CreateTestStaff(employeeNumber: "EMP-2025-ABCDE");
        await _context.Staff.AddAsync(odd);
        await _context.SaveChangesAsync();

        var result = await _repository.GetNextEmployeeNumberInYearAsync(2025);

        result.IsFailure.ShouldBeTrue();
        result.Error.Category.ShouldBe(ErrorCategory.Internal);
    }

    [Fact]
    public async Task GivenEmployeeNumberExists_WhenCheckingExists_ThenReturnsTrue()
    {
        var staff = CreateTestStaff(employeeNumber: "EMP-2025-00001");
        await _context.Staff.AddAsync(staff);
        await _context.SaveChangesAsync();

        var result = await _repository.ExistsByEmployeeNumberAsync("EMP-2025-00001", null);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeTrue();
    }

    [Fact]
    public async Task GivenEmployeeNumberDoesNotExist_WhenCheckingExists_ThenReturnsFalse()
    {
        var result = await _repository.ExistsByEmployeeNumberAsync("EMP-2025-99999", null);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeFalse();
    }

    [Fact]
    public async Task GivenStaff_WhenGettingByEmployeeNumber_ThenReturnsStaff()
    {
        var staff = CreateTestStaff(employeeNumber: "EMP-2025-00001");
        await _context.Staff.AddAsync(staff);
        await _context.SaveChangesAsync();

        var result = await _repository.GetByEmployeeNumberAsync("EMP-2025-00001");

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull();
        result.Value!.EmployeeNumber.ShouldBe("EMP-2025-00001");
    }

    [Fact]
    public async Task GivenExistingStaff_WhenUpdating_ThenChangesArePersisted()
    {
        var staff = CreateTestStaff();
        await _context.Staff.AddAsync(staff);
        await _context.SaveChangesAsync();

        var domainUpdateResult = staff.Update("Jane", "Smith", StaffType.NonMedical, "Nurse", "ER", null, null, "jane@example.com", null);
        domainUpdateResult.IsSuccess.ShouldBeTrue();

        var updateResult = await _repository.UpdateAsync(staff);
        updateResult.IsSuccess.ShouldBeTrue();
        var found = await _context.Staff.FirstOrDefaultAsync(s => s.Id == staff.Id);
        found.ShouldNotBeNull();
        found!.FirstName.ShouldBe("Jane");
        found.LastName.ShouldBe("Smith");
    }

    private static StaffAggregate CreateTestStaff(string employeeNumber = "EMP-2025-00001", string role = "Doctor", StaffType staffType = StaffType.Medical)
    {
        var result = StaffAggregate.Create("John", "Doe", employeeNumber, staffType, role, staffType == StaffType.Medical ? "Emergency" : null, null);
        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}
