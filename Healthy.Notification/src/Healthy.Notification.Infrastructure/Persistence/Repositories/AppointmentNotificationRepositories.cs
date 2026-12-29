using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Repositories;
using Healthy.Notification.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Notification.Infrastructure.Persistence.Repositories;

/// <summary>Envois planifiés ; la prise sous bail utilise <c>FOR UPDATE SKIP LOCKED</c>.</summary>
public sealed class ScheduledNotificationRepository(NotificationDbContext context) : IScheduledNotificationRepository
{
    public Task<ScheduledNotification?> FindAsync(Guid appointmentId, string kind, DateTime dueAt, CancellationToken cancellationToken = default) =>
        context.ScheduledNotifications.FirstOrDefaultAsync(n => n.AppointmentId == appointmentId && n.Kind == kind && n.DueAt == dueAt, cancellationToken);

    public Task<ScheduledNotification?> FindOfferAsync(Guid waitlistOfferId, CancellationToken cancellationToken = default) =>
        context.ScheduledNotifications.FirstOrDefaultAsync(n => n.WaitlistOfferId == waitlistOfferId, cancellationToken);

    public async Task<IReadOnlyList<ScheduledNotification>> ListScheduledAsync(Guid appointmentId, CancellationToken cancellationToken = default) =>
        await context.ScheduledNotifications
            .Where(n => n.AppointmentId == appointmentId && n.Status == ScheduledStatus.Scheduled)
            .ToListAsync(cancellationToken);

    public async Task AddAsync(ScheduledNotification notification, CancellationToken cancellationToken = default) =>
        await context.ScheduledNotifications.AddAsync(notification, cancellationToken);

    public async Task<ScheduledNotification?> RenewLeaseAsync(Guid id, DateTime currentLease, DateTime newLease, CancellationToken cancellationToken = default)
    {
        var renewed = await context.ScheduledNotifications
            .Where(n => n.Id == id && n.Status == ScheduledStatus.Scheduled && n.NextAttemptAt == currentLease)
            .ExecuteUpdateAsync(update => update.SetProperty(n => n.NextAttemptAt, newLease), cancellationToken);
        return renewed == 0 ? null : await context.ScheduledNotifications.FirstOrDefaultAsync(n => n.Id == id, cancellationToken);
    }

    public async Task<int> RemovePendingForRecipientAsync(Guid patientId, CancellationToken cancellationToken = default)
    {
        var pending = await context.ScheduledNotifications
            .Where(n => n.RecipientPatientId == patientId && n.Status == ScheduledStatus.Scheduled)
            .ToListAsync(cancellationToken);
        context.ScheduledNotifications.RemoveRange(pending);
        return pending.Count;
    }

    public async Task<IReadOnlyList<ScheduledNotification>> ClaimDueAsync(
        DateTime now, DateTime leaseUntil, int limit, Guid? id = null, CancellationToken cancellationToken = default)
    {
        // La stratégie de reprise de Npgsql impose d'exécuter la transaction entière par la stratégie d'exécution.
        return await context.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            var claimed = await (id is { } single
                    ? context.ScheduledNotifications.FromSql(
                        $"""SELECT * FROM "ScheduledNotifications" WHERE "Id" = {single} AND "Status" = {ScheduledStatus.Scheduled} AND "NextAttemptAt" <= {now} FOR UPDATE SKIP LOCKED""")
                    : context.ScheduledNotifications.FromSql(
                        $"""SELECT * FROM "ScheduledNotifications" WHERE "Status" = {ScheduledStatus.Scheduled} AND "NextAttemptAt" <= {now} ORDER BY "NextAttemptAt" LIMIT {limit} FOR UPDATE SKIP LOCKED"""))
                .ToListAsync(cancellationToken);
            foreach (var notification in claimed)
                notification.Lease(leaseUntil);

            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return (IReadOnlyList<ScheduledNotification>)claimed;
        });
    }
}

/// <summary>État des rendez-vous connus.</summary>
public sealed class AppointmentScheduleRepository(NotificationDbContext context) : IAppointmentScheduleRepository
{
    public Task<AppointmentSchedule?> GetAsync(Guid appointmentId, CancellationToken cancellationToken = default) =>
        context.AppointmentSchedules.FirstOrDefaultAsync(s => s.Id == appointmentId, cancellationToken);

    public async Task AddAsync(AppointmentSchedule schedule, CancellationToken cancellationToken = default) =>
        await context.AppointmentSchedules.AddAsync(schedule, cancellationToken);
}

/// <summary>Versions des rappels (RLS par établissement).</summary>
public sealed class ReminderSettingsRepository(NotificationDbContext context) : IReminderSettingsRepository
{
    public Task<bool> ExistsAsync(Guid establishmentId, int version, CancellationToken cancellationToken = default) =>
        context.ReminderSettings.AnyAsync(s => s.EstablishmentId == establishmentId && s.Version == version, cancellationToken);

    public async Task AddAsync(ReminderSettings settings, CancellationToken cancellationToken = default) =>
        await context.ReminderSettings.AddAsync(settings, cancellationToken);

    public Task<ReminderSettings?> GetInForceAsync(Guid establishmentId, DateTime at, CancellationToken cancellationToken = default) =>
        context.ReminderSettings
            .Where(s => s.EstablishmentId == establishmentId && s.EffectiveFrom <= at)
            .OrderByDescending(s => s.EffectiveFrom).ThenByDescending(s => s.Version)
            .FirstOrDefaultAsync(cancellationToken);
}

/// <summary>Noms des sites et des praticiens.</summary>
public sealed class DisplayNameRepository(NotificationDbContext context) : IDisplayNameRepository
{
    public Task<DisplayNameProjection?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.DisplayNames.FirstOrDefaultAsync(n => n.Id == id, cancellationToken);

    public async Task AddAsync(DisplayNameProjection projection, CancellationToken cancellationToken = default) =>
        await context.DisplayNames.AddAsync(projection, cancellationToken);
}

/// <summary>Notifications de l'application (RLS par patient).</summary>
public sealed class AppNotificationRepository(NotificationDbContext context) : IAppNotificationRepository
{
    public async Task AddAsync(AppNotification notification, CancellationToken cancellationToken = default) =>
        await context.AppNotifications.AddAsync(notification, cancellationToken);

    public Task<bool> ExistsAsync(Guid scheduledNotificationId, CancellationToken cancellationToken = default) =>
        context.AppNotifications.AnyAsync(n => n.ScheduledNotificationId == scheduledNotificationId, cancellationToken);

    public async Task<(IReadOnlyList<AppNotification> Items, int Total)> ListAsync(Guid patientId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = context.AppNotifications.AsNoTracking().Where(n => n.PatientId == patientId);
        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(n => n.OccurredAt).ThenByDescending(n => n.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return (items, total);
    }

    public Task<int> CountUnreadAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        context.AppNotifications.CountAsync(n => n.PatientId == patientId && n.ReadAt == null, cancellationToken);

    public Task<AppNotification?> GetAsync(Guid id, Guid patientId, CancellationToken cancellationToken = default) =>
        context.AppNotifications.FirstOrDefaultAsync(n => n.Id == id && n.PatientId == patientId, cancellationToken);

    public async Task<int> RemoveAllForPatientAsync(Guid patientId, CancellationToken cancellationToken = default)
    {
        var mine = await context.AppNotifications.Where(n => n.PatientId == patientId).ToListAsync(cancellationToken);
        context.AppNotifications.RemoveRange(mine);
        return mine.Count;
    }
}

/// <summary>Préférences des patients (RLS par patient).</summary>
public sealed class NotificationPreferenceRepository(NotificationDbContext context) : INotificationPreferenceRepository
{
    public Task<NotificationPreference?> GetAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        context.NotificationPreferences.FirstOrDefaultAsync(p => p.PatientId == patientId, cancellationToken);

    public async Task AddAsync(NotificationPreference preference, CancellationToken cancellationToken = default) =>
        await context.NotificationPreferences.AddAsync(preference, cancellationToken);

    public async Task<int> RemoveForPatientAsync(Guid patientId, CancellationToken cancellationToken = default)
    {
        var mine = await context.NotificationPreferences.Where(p => p.PatientId == patientId).ToListAsync(cancellationToken);
        context.NotificationPreferences.RemoveRange(mine);
        return mine.Count;
    }
}
