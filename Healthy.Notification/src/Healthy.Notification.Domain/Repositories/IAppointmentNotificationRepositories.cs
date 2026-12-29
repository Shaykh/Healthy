using Healthy.Notification.Domain.Entities;

namespace Healthy.Notification.Domain.Repositories;

/// <summary>Envois planifiés (<c>scheduled_notifications</c>).</summary>
public interface IScheduledNotificationRepository
{
    /// <summary>Lit l'envoi d'un rendez-vous pour une nature et une échéance (clé unique).</summary>
    Task<ScheduledNotification?> FindAsync(Guid appointmentId, string kind, DateTime dueAt, CancellationToken cancellationToken = default);

    /// <summary>Lit l'envoi d'une offre de liste d'attente.</summary>
    Task<ScheduledNotification?> FindOfferAsync(Guid waitlistOfferId, CancellationToken cancellationToken = default);

    /// <summary>Envois non encore effectués d'un rendez-vous.</summary>
    Task<IReadOnlyList<ScheduledNotification>> ListScheduledAsync(Guid appointmentId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute un envoi (écriture non validée).</summary>
    Task AddAsync(ScheduledNotification notification, CancellationToken cancellationToken = default);

    /// <summary>
    /// Prend le bail (<c>FOR UPDATE SKIP LOCKED</c>, validé aussitôt) des envois échus, ou du seul envoi <paramref name="id"/> s'il est échu : deux instances ne traitent jamais le même.
    /// </summary>
    Task<IReadOnlyList<ScheduledNotification>> ClaimDueAsync(DateTime now, DateTime leaseUntil, int limit, Guid? id = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Prolonge jusqu'à <paramref name="newLease"/> (écriture validée aussitôt, en une instruction) le bail d'un envoi toujours en attente et encore sous le bail
    /// <paramref name="currentLease"/>, puis le relit ; <see langword="null"/> s'il a été envoyé, annulé, supprimé ou repris par une autre passe.
    /// </summary>
    Task<ScheduledNotification?> RenewLeaseAsync(Guid id, DateTime currentLease, DateTime newLease, CancellationToken cancellationToken = default);

    /// <summary>Retire (écriture non validée) les envois en attente adressés à ce patient, y compris en tant que responsable d'une personne à charge ; renvoie leur nombre.</summary>
    Task<int> RemovePendingForRecipientAsync(Guid patientId, CancellationToken cancellationToken = default);
}

/// <summary>État des rendez-vous (<see cref="AppointmentSchedule"/>).</summary>
public interface IAppointmentScheduleRepository
{
    Task<AppointmentSchedule?> GetAsync(Guid appointmentId, CancellationToken cancellationToken = default);

    Task AddAsync(AppointmentSchedule schedule, CancellationToken cancellationToken = default);
}

/// <summary>Versions des rappels des établissements.</summary>
public interface IReminderSettingsRepository
{
    Task<bool> ExistsAsync(Guid establishmentId, int version, CancellationToken cancellationToken = default);

    Task AddAsync(ReminderSettings settings, CancellationToken cancellationToken = default);

    /// <summary>Version en vigueur à l'instant donné ; <see langword="null"/> sans version connue.</summary>
    Task<ReminderSettings?> GetInForceAsync(Guid establishmentId, DateTime at, CancellationToken cancellationToken = default);
}

/// <summary>Noms des sites et des praticiens.</summary>
public interface IDisplayNameRepository
{
    Task<DisplayNameProjection?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task AddAsync(DisplayNameProjection projection, CancellationToken cancellationToken = default);
}

/// <summary>Notifications de l'application.</summary>
public interface IAppNotificationRepository
{
    Task AddAsync(AppNotification notification, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(Guid scheduledNotificationId, CancellationToken cancellationToken = default);

    /// <summary>Notifications du patient, de la plus récente à la plus ancienne.</summary>
    Task<(IReadOnlyList<AppNotification> Items, int Total)> ListAsync(Guid patientId, int page, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>Nombre de notifications non lues du patient, toutes pages confondues.</summary>
    Task<int> CountUnreadAsync(Guid patientId, CancellationToken cancellationToken = default);

    /// <summary>Lit une notification du patient ; <see langword="null"/> si elle est inconnue ou à un autre.</summary>
    Task<AppNotification?> GetAsync(Guid id, Guid patientId, CancellationToken cancellationToken = default);

    /// <summary>Retire (écriture non validée) toutes les notifications du patient ; renvoie leur nombre.</summary>
    Task<int> RemoveAllForPatientAsync(Guid patientId, CancellationToken cancellationToken = default);
}

/// <summary>Préférences des patients.</summary>
public interface INotificationPreferenceRepository
{
    Task<NotificationPreference?> GetAsync(Guid patientId, CancellationToken cancellationToken = default);

    Task AddAsync(NotificationPreference preference, CancellationToken cancellationToken = default);

    /// <summary>Retire (écriture non validée) les préférences du patient ; renvoie leur nombre.</summary>
    Task<int> RemoveForPatientAsync(Guid patientId, CancellationToken cancellationToken = default);
}
