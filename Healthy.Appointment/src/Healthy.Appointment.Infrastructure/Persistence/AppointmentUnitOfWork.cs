using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Infrastructure.Persistence;

/// <summary>Unité de travail d'Appointment : traduit les refus des contraintes (exclusion, inscription unique) et les conflits de concurrence sur un rendez-vous en exceptions du domaine.</summary>
public sealed class AppointmentUnitOfWork(AppointmentDbContext context) : IUnitOfWork
{
    /// <summary>Code SQLSTATE d'une violation de contrainte d'exclusion (<c>exclusion_violation</c>).</summary>
    internal const string ExclusionViolation = "23P01";

    /// <summary>Nom de la contrainte d'exclusion des rendez-vous d'un même patient (D4).</summary>
    internal const string PatientOverlapConstraint = "appointments_patient_no_overlap";

    /// <summary>Code SQLSTATE d'une violation d'unicité (<c>unique_violation</c>).</summary>
    internal const string UniqueViolation = "23505";

    /// <summary>Nom de l'index unique des inscriptions actives à la liste d'attente.</summary>
    internal const string ActiveWaitlistEntryIndex = "IX_WaitlistEntries_PatientId_ProfessionalId";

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
        PostgresException { SqlState: UniqueViolation, ConstraintName: ActiveWaitlistEntryIndex } => new DuplicateWaitlistEntryException(exception),
        _ when exception is DbUpdateConcurrencyException && exception.Entries.Any(e => e.Entity is AppointmentAggregate or OccupiedSlot) => new ConcurrentUpdateException(exception),
        _ => null
    };
}
