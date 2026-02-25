using Healthy.Shared.Domain.Common;
using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using StaffAggregate = Healthy.Staff.Domain.Aggregates.Staff;

namespace Healthy.Staff.Infrastructure.Persistence.Repositories;

/// <summary>
/// Entity Framework Core implementation of the staff repository.
/// </summary>
public sealed class StaffRepository(StaffDbContext context) : IStaffRepository
{
    private readonly StaffDbContext _context = context;

    public async Task<Result<StaffAggregate>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var staff = await _context.Staff
                .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

            if (staff == null)
                return Result.Failure<StaffAggregate>(Error.NotFound("Staff", id));

            return Result.Success(staff);
        }
        catch (Exception ex)
        {
            return Result.Failure<StaffAggregate>(new Error("Internal", $"Error retrieving staff: {ex.Message}"));
        }
    }

    public async Task<Result<StaffAggregate?>> GetByEmployeeNumberAsync(string employeeNumber, CancellationToken cancellationToken = default)
    {
        try
        {
            var staff = await _context.Staff
                .FirstOrDefaultAsync(s => s.EmployeeNumber == employeeNumber, cancellationToken);

            return Result.Success<StaffAggregate?>(staff);
        }
        catch (Exception ex)
        {
            return Result.Failure<StaffAggregate?>(new Error("Internal", $"Error retrieving staff: {ex.Message}"));
        }
    }

    public async Task<Result<IEnumerable<StaffAggregate>>> GetAsync(
        string? search = null,
        StaffType? staffType = null,
        string? role = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.Staff.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(s =>
                    s.FirstName.ToLower().Contains(term) ||
                    s.LastName.ToLower().Contains(term) ||
                    s.EmployeeNumber.ToLower().Contains(term) ||
                    (s.Email != null && s.Email.ToLower().Contains(term)) ||
                    (s.Department != null && s.Department.ToLower().Contains(term)));
            }

            if (staffType.HasValue)
                query = query.Where(s => s.StaffType == staffType.Value);

            if (!string.IsNullOrWhiteSpace(role))
                query = query.Where(s => s.Role == role.Trim());

            var staffList = await query
                .OrderBy(s => s.LastName)
                .ThenBy(s => s.FirstName)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            return Result.Success<IEnumerable<StaffAggregate>>(staffList);
        }
        catch (Exception ex)
        {
            return Result.Failure<IEnumerable<StaffAggregate>>(new Error("Internal", $"Error retrieving staff: {ex.Message}"));
        }
    }

    public async Task<Result<int>> GetTotalCountAsync(string? search = null, StaffType? staffType = null, string? role = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.Staff.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(s =>
                    s.FirstName.ToLower().Contains(term) ||
                    s.LastName.ToLower().Contains(term) ||
                    s.EmployeeNumber.ToLower().Contains(term) ||
                    (s.Email != null && s.Email.ToLower().Contains(term)) ||
                    (s.Department != null && s.Department.ToLower().Contains(term)));
            }

            if (staffType.HasValue)
                query = query.Where(s => s.StaffType == staffType.Value);

            if (!string.IsNullOrWhiteSpace(role))
                query = query.Where(s => s.Role == role.Trim());

            var count = await query.CountAsync(cancellationToken);
            return Result.Success(count);
        }
        catch (Exception ex)
        {
            return Result.Failure<int>(new Error("Internal", $"Error counting staff: {ex.Message}"));
        }
    }

    public async Task<Result<int>> GetNextEmployeeNumberInYearAsync(int year, CancellationToken cancellationToken = default)
    {
        try
        {
            var prefix = $"EMP-{year}-";
            var count = await _context.Staff
                .Where(s => s.EmployeeNumber.StartsWith(prefix))
                .CountAsync(cancellationToken);

            return Result.Success(count + 1);
        }
        catch (Exception ex)
        {
            return Result.Failure<int>(new Error("Internal", $"Error getting next employee number: {ex.Message}"));
        }
    }

    public async Task<Result<StaffAggregate>> AddAsync(StaffAggregate staff, CancellationToken cancellationToken = default)
    {
        try
        {
            await _context.Staff.AddAsync(staff, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);
            return Result.Success(staff);
        }
        catch (DbUpdateException ex)
        {
            return Result.Failure<StaffAggregate>(Error.Conflict($"Error adding staff: {ex.Message}"));
        }
        catch (Exception ex)
        {
            return Result.Failure<StaffAggregate>(new Error("Internal", $"Error adding staff: {ex.Message}"));
        }
    }

    public async Task<Result> UpdateAsync(StaffAggregate staff, CancellationToken cancellationToken = default)
    {
        try
        {
            _context.Staff.Update(staff);
            await _context.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException ex)
        {
            return Result.Failure(Error.Conflict($"Concurrency conflict updating staff: {ex.Message}"));
        }
        catch (DbUpdateException ex)
        {
            return Result.Failure(Error.Conflict($"Error updating staff: {ex.Message}"));
        }
        catch (Exception ex)
        {
            return Result.Failure(new Error("Internal", $"Error updating staff: {ex.Message}"));
        }
    }

    public async Task<Result> DeleteAsync(StaffAggregate staff, CancellationToken cancellationToken = default)
    {
        try
        {
            staff.Delete();
            _context.Staff.Update(staff);
            await _context.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateException ex)
        {
            return Result.Failure(Error.Conflict($"Error deleting staff: {ex.Message}"));
        }
        catch (Exception ex)
        {
            return Result.Failure(new Error("Internal", $"Error deleting staff: {ex.Message}"));
        }
    }

    public async Task<Result<bool>> ExistsByEmployeeNumberAsync(string employeeNumber, Guid? excludeStaffId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.Staff.Where(s => s.EmployeeNumber == employeeNumber);
            if (excludeStaffId.HasValue)
                query = query.Where(s => s.Id != excludeStaffId.Value);

            var exists = await query.AnyAsync(cancellationToken);
            return Result.Success(exists);
        }
        catch (Exception ex)
        {
            return Result.Failure<bool>(new Error("Internal", $"Error checking employee number: {ex.Message}"));
        }
    }
}
