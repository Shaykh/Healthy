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

    /// <summary>Nom de la contrainte d'exclusion des rendez-vous d'un même patient (D4).</summary>
    internal const string PatientOverlapConstraint = "appointments_patient_no_overlap";

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (Translate(ex) is { } translated)
        {
            throw translated;
        }
    }

    /// <summary>
    /// Traduit une violation de contrainte d'exclusion (<c>23P01</c>) d'après le nom de la contrainte : <c>appointments_patient_no_overlap</c> donne <see cref="PatientPeriodConflictException"/>,
    /// toute autre (<c>slots_no_overlap</c>) donne <see cref="OccupiedPeriodConflictException"/> ; <see langword="null"/> pour une autre erreur.
    /// </summary>
    public static Exception? Translate(DbUpdateException exception) => exception.InnerException switch
    {
        PostgresException { SqlState: ExclusionViolation, ConstraintName: PatientOverlapConstraint } => new PatientPeriodConflictException(exception),
        PostgresException { SqlState: ExclusionViolation } => new OccupiedPeriodConflictException(exception),
        _ => null
    };
}
