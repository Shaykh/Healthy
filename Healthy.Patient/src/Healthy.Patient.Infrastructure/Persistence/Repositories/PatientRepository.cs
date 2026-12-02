using System.Globalization;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using PatientAggregate = Healthy.Patient.Domain.Aggregates.Patient;

namespace Healthy.Patient.Infrastructure.Persistence.Repositories;

/// <summary>
/// Implémentation Entity Framework Core du repository des patients.
/// </summary>
public sealed class PatientRepository(PatientDbContext context) : IPatientRepository
{
    private readonly PatientDbContext _context = context;

    public async Task<Result<PatientAggregate>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            var patient = await _context.Patients
                .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

            if (patient == null)
                return Result.Failure<PatientAggregate>(Error.NotFound("Patient", id));

            return Result.Success(patient);
        }
        catch (Exception ex)
        {
            return Result.Failure<PatientAggregate>(new Error("Internal", $"Error retrieving patient: {ex.Message}"));
        }
    }

    public async Task<Result<PatientAggregate?>> GetByPatientNumberAsync(string patientNumber, CancellationToken cancellationToken = default)
    {
        try
        {
            var patient = await _context.Patients
                .FirstOrDefaultAsync(p => p.PatientNumber == patientNumber, cancellationToken);

            return Result.Success<PatientAggregate?>(patient);
        }
        catch (Exception ex)
        {
            return Result.Failure<PatientAggregate?>(new Error("Internal", $"Error retrieving patient: {ex.Message}"));
        }
    }

    public async Task<Result<IEnumerable<PatientAggregate>>> GetAsync(
        string? search = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.Patients.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(p =>
                    p.FirstName.ToLower().Contains(term) ||
                    p.LastName.ToLower().Contains(term) ||
                    (p.PatientNumber != null && p.PatientNumber.ToLower().Contains(term)) ||
                    (p.Email != null && p.Email.ToLower().Contains(term)));
            }

            var patients = await query
                .OrderBy(p => p.LastName)
                .ThenBy(p => p.FirstName)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            return Result.Success<IEnumerable<PatientAggregate>>(patients);
        }
        catch (Exception ex)
        {
            return Result.Failure<IEnumerable<PatientAggregate>>(new Error("Internal", $"Error retrieving patients: {ex.Message}"));
        }
    }

    public async Task<Result<int>> GetTotalCountAsync(string? search = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.Patients.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(p =>
                    p.FirstName.ToLower().Contains(term) ||
                    p.LastName.ToLower().Contains(term) ||
                    (p.PatientNumber != null && p.PatientNumber.ToLower().Contains(term)) ||
                    (p.Email != null && p.Email.ToLower().Contains(term)));
            }

            var count = await query.CountAsync(cancellationToken);
            return Result.Success(count);
        }
        catch (Exception ex)
        {
            return Result.Failure<int>(new Error("Internal", $"Error counting patients: {ex.Message}"));
        }
    }

    public async Task<Result<int>> GetNextPatientNumberInYearAsync(int year, CancellationToken cancellationToken = default)
    {
        try
        {
            var prefix = $"PAT-{year}-";

            // D21 : compteur annuel PostgreSQL, incrémenté atomiquement (pas de course entre créations simultanées).
            if (_context.Database.IsRelational())
                return Result.Success(await IncrementAnnualCounterAsync(year, prefix, cancellationToken));

            // Fournisseur non relationnel (tests unitaires avec la base InMemory, qui n'exécute pas de SQL brut) : repli sur le plus grand numéro existant.

            // Les lignes supprimées logiquement sont incluses : l'index unique les couvre encore.
            // Les suffixes sont complétés par des zéros à 5 chiffres au minimum (6 chiffres ou plus au-delà de 99 999) :
            // le tri se fait par longueur puis par valeur, ce qui suit l'ordre numérique (traduit en SQL par length()).
            var highest = await _context.Patients
                .IgnoreQueryFilters()
                .Where(p => p.PatientNumber.StartsWith(prefix))
                .OrderByDescending(p => p.PatientNumber.Length)
                .ThenByDescending(p => p.PatientNumber)
                .Select(p => p.PatientNumber)
                .FirstOrDefaultAsync(cancellationToken);

            if (highest is null)
                return Result.Success(1);

            if (!int.TryParse(highest.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var sequence))
                return Result.Failure<int>(new Error("Internal", $"Error getting next patient number: unexpected number format '{highest}'"));

            return Result.Success(sequence + 1);
        }
        catch (Exception ex)
        {
            return Result.Failure<int>(new Error("Internal", $"Error getting next patient number: {ex.Message}"));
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
                    COALESCE((SELECT MAX(CAST(substring("PatientNumber" FROM CAST(@suffixStart AS integer)) AS integer))
                              FROM "Patients"
                              WHERE "PatientNumber" LIKE @pattern), 0) + 1)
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
    public async Task<Result<PatientAggregate>> AddAsync(PatientAggregate patient, CancellationToken cancellationToken = default)
    {
        try
        {
            await _context.Patients.AddAsync(patient, cancellationToken);
            return Result.Success(patient);
        }
        catch (Exception ex)
        {
            return Result.Failure<PatientAggregate>(new Error("Internal", $"Error adding patient: {ex.Message}"));
        }
    }

    public Task<Result> UpdateAsync(PatientAggregate patient, CancellationToken cancellationToken = default)
    {
        try
        {
            _context.Patients.Update(patient);
            return Task.FromResult(Result.Success());
        }
        catch (Exception ex)
        {
            return Task.FromResult(Result.Failure(new Error("Internal", $"Error updating patient: {ex.Message}")));
        }
    }

    public Task<Result> DeleteAsync(PatientAggregate patient, CancellationToken cancellationToken = default)
    {
        try
        {
            patient.Delete();
            _context.Patients.Update(patient);
            return Task.FromResult(Result.Success());
        }
        catch (Exception ex)
        {
            return Task.FromResult(Result.Failure(new Error("Internal", $"Error deleting patient: {ex.Message}")));
        }
    }

    public async Task<Result<bool>> ExistsByPatientNumberAsync(string patientNumber, Guid? excludePatientId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.Patients.Where(p => p.PatientNumber == patientNumber);
            if (excludePatientId.HasValue)
                query = query.Where(p => p.Id != excludePatientId.Value);

            var exists = await query.AnyAsync(cancellationToken);
            return Result.Success(exists);
        }
        catch (Exception ex)
        {
            return Result.Failure<bool>(new Error("Internal", $"Error checking patient number: {ex.Message}"));
        }
    }
}
