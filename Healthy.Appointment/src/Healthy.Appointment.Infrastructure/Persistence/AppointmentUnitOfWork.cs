using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Healthy.Appointment.Infrastructure.Persistence;

/// <summary>Unité de travail d'Appointment : traduit le refus de la contrainte d'exclusion des périodes occupées en <see cref="OccupiedPeriodConflictException"/>.</summary>
public sealed class AppointmentUnitOfWork(AppointmentDbContext context) : IUnitOfWork
{
    /// <summary>Code SQLSTATE d'une violation de contrainte d'exclusion (<c>exclusion_violation</c>).</summary>
    internal const string ExclusionViolation = "23P01";

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: ExclusionViolation })
        {
            throw new OccupiedPeriodConflictException(ex);
        }
    }
}
