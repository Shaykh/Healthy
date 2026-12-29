using Healthy.Notification.Application.Appointments;
using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Repositories;
using Healthy.Notification.Domain.Scheduling;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Staff;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>
/// <c>appointment.booked</c> : SMS de confirmation au responsable (RG-039) et planification des rappels selon les <c>reminders</c> de l'établissement en vigueur à la réservation (RG-083).
/// Idempotent : la clé unique <c>(rendez-vous, nature, échéance)</c> absorbe le rejeu. Une réservation reçue après l'annulation ne produit rien.
/// </summary>
public sealed class AppointmentBookedIntegrationEventHandler(
    IAppointmentScheduleRepository schedules,
    IScheduledNotificationRepository scheduled,
    IReminderSettingsRepository settings,
    IEstablishmentContextAccessor contextAccessor,
    INotificationDelivery delivery,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    AppointmentNotificationOptions options) : IIntegrationEventHandler<AppointmentBookedIntegrationEvent>
{
    public async Task HandleAsync(AppointmentBookedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var occurredAt = EventTime.Truncate(integrationEvent.OccurredOn);
        var reminders = ReminderSchedule.Default;
        if (integrationEvent.EstablishmentId is { } establishmentId)
        {
            using (contextAccessor.Use(establishmentId))
                reminders = (await settings.GetInForceAsync(establishmentId, integrationEvent.OccurredOn, cancellationToken))?.Reminders ?? reminders;
        }

        var schedule = await schedules.GetAsync(integrationEvent.AppointmentId, cancellationToken);
        if (schedule is null)
        {
            schedule = AppointmentSchedule.Create(integrationEvent.AppointmentId, EventTime.Truncate(integrationEvent.Start), occurredAt);
            await schedules.AddAsync(schedule, cancellationToken);
        }

        if (schedule.Reminders.Count == 0)
            schedule.RecordReminders(reminders);

        if (schedule.Cancelled)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return;
        }

        var confirmation = await scheduled.FindAsync(integrationEvent.AppointmentId, NotificationKinds.Confirmation, occurredAt, cancellationToken);
        if (confirmation is null)
        {
            confirmation = New(NotificationKinds.Confirmation, occurredAt);
            await scheduled.AddAsync(confirmation, cancellationToken);
        }

        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(options.TimeZone);
        foreach (var dueAt in ReminderSchedule.UpcomingDueTimes(schedule.Reminders, schedule.Start, clock.GetUtcNow().UtcDateTime, timeZone))
        {
            if (await scheduled.FindAsync(integrationEvent.AppointmentId, NotificationKinds.Reminder, dueAt, cancellationToken) is null)
                await scheduled.AddAsync(New(NotificationKinds.Reminder, dueAt), cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await delivery.DispatchAsync(confirmation.Id, cancellationToken);

        ScheduledNotification New(string kind, DateTime dueAt) => ScheduledNotification.Create(
            kind, integrationEvent.BookedByPatientId, dueAt, integrationEvent.ProfessionalId, integrationEvent.SiteId, schedule.Start,
            integrationEvent.AppointmentId, integrationEvent.Code);
    }
}

/// <summary>
/// <c>appointment.cancelled.v2</c> : annule les envois en attente et envoie le SMS d'annulation (RG-049), sauf annulation par le patient d'un rendez-vous jamais confirmé
/// (<c>WasConfirmed</c> faux, itération 17) : notification de l'application seule. Idempotent.
/// </summary>
public sealed class AppointmentCancelledIntegrationEventHandler(
    IAppointmentScheduleRepository schedules,
    IScheduledNotificationRepository scheduled,
    INotificationDelivery delivery,
    IUnitOfWork unitOfWork) : IIntegrationEventHandler<AppointmentCancelledV2IntegrationEvent>
{
    public async Task HandleAsync(AppointmentCancelledV2IntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var occurredAt = EventTime.Truncate(integrationEvent.OccurredOn);
        var schedule = await schedules.GetAsync(integrationEvent.AppointmentId, cancellationToken);
        if (schedule is null)
        {
            schedule = AppointmentSchedule.Create(integrationEvent.AppointmentId, EventTime.Truncate(integrationEvent.Start), occurredAt);
            await schedules.AddAsync(schedule, cancellationToken);
        }

        schedule.Cancel(occurredAt);
        foreach (var pending in await scheduled.ListScheduledAsync(integrationEvent.AppointmentId, cancellationToken))
        {
            if (NotificationKinds.IsSupersededByAppointmentChange(pending.Kind))
                pending.Cancel();
        }

        var kind = !integrationEvent.WasConfirmed && integrationEvent.CancelledBy == "patient"
            ? NotificationKinds.CancellationInApplicationOnly
            : NotificationKinds.Cancellation;
        var cancellation = await scheduled.FindAsync(integrationEvent.AppointmentId, kind, occurredAt, cancellationToken);
        if (cancellation is null)
        {
            cancellation = ScheduledNotification.Create(
                kind, integrationEvent.BookedByPatientId, occurredAt, integrationEvent.ProfessionalId, integrationEvent.SiteId,
                EventTime.Truncate(integrationEvent.Start), integrationEvent.AppointmentId, integrationEvent.Code);
            await scheduled.AddAsync(cancellation, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await delivery.DispatchAsync(cancellation.Id, cancellationToken);
    }
}

/// <summary>
/// <c>appointment.rescheduled.v2</c> : replanifie les rappels (mêmes rappels qu'à la réservation) et envoie le SMS de déplacement. Un déplacement plus ancien que l'état connu,
/// ou reçu après l'annulation, est ignoré.
/// </summary>
public sealed class AppointmentRescheduledIntegrationEventHandler(
    IAppointmentScheduleRepository schedules,
    IScheduledNotificationRepository scheduled,
    INotificationDelivery delivery,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    AppointmentNotificationOptions options) : IIntegrationEventHandler<AppointmentRescheduledV2IntegrationEvent>
{
    public async Task HandleAsync(AppointmentRescheduledV2IntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var occurredAt = EventTime.Truncate(integrationEvent.OccurredOn);
        var newStart = EventTime.Truncate(integrationEvent.NewStart);
        var schedule = await schedules.GetAsync(integrationEvent.AppointmentId, cancellationToken);
        if (schedule is null)
        {
            schedule = AppointmentSchedule.Create(integrationEvent.AppointmentId, newStart, occurredAt);
            await schedules.AddAsync(schedule, cancellationToken);
        }
        else if (!schedule.Reschedule(newStart, occurredAt))
        {
            return;
        }

        foreach (var pending in await scheduled.ListScheduledAsync(integrationEvent.AppointmentId, cancellationToken))
        {
            if (NotificationKinds.IsSupersededByAppointmentChange(pending.Kind) && !(pending.Kind == NotificationKinds.Rescheduling && pending.DueAt == occurredAt))
                pending.Cancel();
        }

        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(options.TimeZone);
        foreach (var dueAt in ReminderSchedule.UpcomingDueTimes(schedule.Reminders, newStart, clock.GetUtcNow().UtcDateTime, timeZone))
        {
            var existing = await scheduled.FindAsync(integrationEvent.AppointmentId, NotificationKinds.Reminder, dueAt, cancellationToken);
            if (existing is null)
                await scheduled.AddAsync(New(NotificationKinds.Reminder, dueAt), cancellationToken);
            else
                existing.Revive(integrationEvent.BookedByPatientId, integrationEvent.ProfessionalId, integrationEvent.SiteId, newStart);
        }

        var rescheduling = await scheduled.FindAsync(integrationEvent.AppointmentId, NotificationKinds.Rescheduling, occurredAt, cancellationToken);
        if (rescheduling is null)
        {
            rescheduling = New(NotificationKinds.Rescheduling, occurredAt);
            await scheduled.AddAsync(rescheduling, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await delivery.DispatchAsync(rescheduling.Id, cancellationToken);

        ScheduledNotification New(string kind, DateTime dueAt) => ScheduledNotification.Create(
            kind, integrationEvent.BookedByPatientId, dueAt, integrationEvent.ProfessionalId, integrationEvent.SiteId, newStart,
            integrationEvent.AppointmentId, integrationEvent.Code);
    }
}

/// <summary><c>appointment.slot-released</c> : SMS d'offre avec son lien au patient destinataire ; une offre échue n'est plus envoyée. Idempotent par offre.</summary>
public sealed class SlotReleasedIntegrationEventHandler(
    IScheduledNotificationRepository scheduled,
    INotificationDelivery delivery,
    IUnitOfWork unitOfWork) : IIntegrationEventHandler<SlotReleasedIntegrationEvent>
{
    public async Task HandleAsync(SlotReleasedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var offer = await scheduled.FindOfferAsync(integrationEvent.OfferId, cancellationToken);
        if (offer is null)
        {
            offer = ScheduledNotification.Create(
                NotificationKinds.WaitlistOffer, integrationEvent.RecipientPatientId, EventTime.Truncate(integrationEvent.OccurredOn), integrationEvent.ProfessionalId, integrationEvent.SiteId,
                EventTime.Truncate(integrationEvent.Start), waitlistOfferId: integrationEvent.OfferId, expiresAt: EventTime.Truncate(integrationEvent.ExpiresAt));
            await scheduled.AddAsync(offer, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        await delivery.DispatchAsync(offer.Id, cancellationToken);
    }
}

/// <summary><c>directory.establishment-settings-changed</c> : projette les <c>reminders</c> de chaque version (RG-083).</summary>
public sealed class EstablishmentReminderSettingsChangedIntegrationEventHandler(
    IReminderSettingsRepository settings,
    IEstablishmentContextAccessor contextAccessor,
    IUnitOfWork unitOfWork) : IIntegrationEventHandler<EstablishmentSettingsChangedIntegrationEvent>
{
    public async Task HandleAsync(EstablishmentSettingsChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        if (integrationEvent.EstablishmentId is not { } establishmentId)
            throw new PermanentIntegrationEventException("directory.establishment-settings-changed carries no establishment.");

        using (contextAccessor.Use(establishmentId))
        {
            if (await settings.ExistsAsync(establishmentId, integrationEvent.Version, cancellationToken))
                return;

            await settings.AddAsync(
                ReminderSettings.Create(establishmentId, integrationEvent.Version, integrationEvent.Settings.Reminders, EventTime.Truncate(integrationEvent.EffectiveFrom)), cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }
}

/// <summary><c>directory.site-changed</c> : nom du site des SMS.</summary>
public sealed class SiteNameChangedIntegrationEventHandler(
    IDisplayNameRepository names,
    IUnitOfWork unitOfWork) : IIntegrationEventHandler<SiteChangedIntegrationEvent>
{
    public Task HandleAsync(SiteChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default) =>
        DisplayNames.ApplyAsync(names, unitOfWork, integrationEvent.SiteId, DisplayNameProjection.Site, integrationEvent.Name, integrationEvent.OccurredOn, cancellationToken);
}

/// <summary><c>staff.professional-profile-changed</c> : nom affiché du praticien des SMS. Profession, spécialités et présentation ne sont <b>pas</b> conservées.</summary>
public sealed class ProfessionalNameChangedIntegrationEventHandler(
    IDisplayNameRepository names,
    IUnitOfWork unitOfWork) : IIntegrationEventHandler<ProfessionalProfileChangedIntegrationEvent>
{
    public Task HandleAsync(ProfessionalProfileChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default) =>
        DisplayNames.ApplyAsync(names, unitOfWork, integrationEvent.ProfessionalId, DisplayNameProjection.Professional, integrationEvent.DisplayName, integrationEvent.OccurredOn, cancellationToken);
}

/// <summary>Création ou mise à jour d'un nom projeté.</summary>
internal static class DisplayNames
{
    public static async Task ApplyAsync(
        IDisplayNameRepository names, IUnitOfWork unitOfWork, Guid id, string kind, string name, DateTime occurredAt, CancellationToken cancellationToken)
    {
        var at = EventTime.Truncate(occurredAt);
        var existing = await names.GetAsync(id, cancellationToken);
        if (existing is null)
            await names.AddAsync(DisplayNameProjection.Create(id, kind, name, at), cancellationToken);
        else if (!existing.Apply(name, at))
            return;

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
