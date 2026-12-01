using System.Globalization;
using Healthy.Shared.Domain.Common;
using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using StaffAggregate = Healthy.Staff.Domain.Aggregates.Staff;

namespace Healthy.Staff.Infrastructure.Persistence.Repositories;

/// <summary>
/// Implémentation Entity Framework Core du repository du personnel.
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

            // D21 : compteur annuel PostgreSQL, incrémenté atomiquement (pas de course entre créations simultanées).
            if (_context.Database.IsRelational())
                return Result.Success(await IncrementAnnualCounterAsync(year, prefix, cancellationToken));

            // Fournisseur non relationnel (tests unitaires avec la base InMemory, qui n'exécute pas de SQL brut) : repli sur le plus grand numéro existant.

            // Les lignes supprimées logiquement sont incluses : l'index unique les couvre encore.
            // Les suffixes sont complétés par des zéros à 5 chiffres au minimum (6 chiffres ou plus au-delà de 99 999) :
            // le tri se fait par longueur puis par valeur, ce qui suit l'ordre numérique (traduit en SQL par length()).
            var highest = await _context.Staff
                .IgnoreQueryFilters()
                .Where(s => s.EmployeeNumber.StartsWith(prefix))
                .OrderByDescending(s => s.EmployeeNumber.Length)
                .ThenByDescending(s => s.EmployeeNumber)
                .Select(s => s.EmployeeNumber)
                .FirstOrDefaultAsync(cancellationToken);

            if (highest is null)
                return Result.Success(1);

            if (!int.TryParse(highest.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var sequence))
                return Result.Failure<int>(new Error("Internal", $"Error getting next employee number: unexpected number format '{highest}'"));

            return Result.Success(sequence + 1);
        }
        catch (Exception ex)
        {
            return Result.Failure<int>(new Error("Internal", $"Error getting next employee number: {ex.Message}"));
        }
    }

    /// <summary>
    /// Incrémente atomiquement le compteur de l'année et renvoie le numéro attribué (D21). Au premier incrément d'une année,
    /// le compteur part du plus grand suffixe existant (lignes supprimées logiquement comprises, AN-01), + 1, dans la même instruction :
    /// une base existante continue sans collision. L'incrément n'est pas dans la transaction de <c>SaveChanges</c> (aucune transaction
    /// explicite n'englobe la création) : si la création échoue ensuite, le numéro est perdu (trou accepté par D21).
    /// </summary>
    private async Task<int> IncrementAnnualCounterAsync(int year, string prefix, CancellationToken cancellationToken)
    {
        var database = _context.Database;
        await database.OpenConnectionAsync(cancellationToken);
        try
        {
            await using var command = database.GetDbConnection().CreateCommand();
            command.Transaction = database.CurrentTransaction?.GetDbTransaction();
            command.CommandText = """
                INSERT INTO "AnnualNumberCounters" ("Year", "LastValue")
                VALUES (
                    CAST(@year AS integer),
                    COALESCE((SELECT MAX(CAST(substring("EmployeeNumber" FROM CAST(@suffixStart AS integer)) AS integer))
                              FROM "Staff"
                              WHERE "EmployeeNumber" LIKE @pattern), 0) + 1)
                ON CONFLICT ("Year") DO UPDATE SET "LastValue" = "AnnualNumberCounters"."LastValue" + 1
                RETURNING "LastValue"
                """;
            AddParameter(command, "@year", year);
            AddParameter(command, "@suffixStart", prefix.Length + 1);
            AddParameter(command, "@pattern", prefix + "%");

            var value = await command.ExecuteScalarAsync(cancellationToken);
            return Convert.ToInt32(value, CultureInfo.InvariantCulture);
        }
        finally
        {
            await database.CloseConnectionAsync();
        }
    }

    private static void AddParameter(System.Data.Common.DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
    public async Task<Result<StaffAggregate>> AddAsync(StaffAggregate staff, CancellationToken cancellationToken = default)
    {
        try
        {
            await _context.Staff.AddAsync(staff, cancellationToken);
            return Result.Success(staff);
        }
        catch (Exception ex)
        {
            return Result.Failure<StaffAggregate>(new Error("Internal", $"Error adding staff: {ex.Message}"));
        }
    }

    public Task<Result> UpdateAsync(StaffAggregate staff, CancellationToken cancellationToken = default)
    {
        try
        {
            _context.Staff.Update(staff);
            return Task.FromResult(Result.Success());
        }
        catch (Exception ex)
        {
            return Task.FromResult(Result.Failure(new Error("Internal", $"Error updating staff: {ex.Message}")));
        }
    }

    public Task<Result> DeleteAsync(StaffAggregate staff, CancellationToken cancellationToken = default)
    {
        try
        {
            staff.Delete();
            _context.Staff.Update(staff);
            return Task.FromResult(Result.Success());
        }
        catch (Exception ex)
        {
            return Task.FromResult(Result.Failure(new Error("Internal", $"Error deleting staff: {ex.Message}")));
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
