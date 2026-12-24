using System.Net.Sockets;
using Healthy.Notification.Application.Sms;
using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Repositories;
using Healthy.Notification.Domain.Scheduling;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Notification;
using Microsoft.Extensions.Logging;

namespace Healthy.Notification.Application.Appointments;

/// <summary>
/// Envoi des SMS planifiés (D11). Chaque envoi est pris sous bail (<c>SKIP LOCKED</c>), son texte rendu à l'envoi, puis la notification de l'application de même contenu est créée
/// (US-046). La préférence <c>reminders</c> est lue <b>à l'envoi</b> ; un rappel dont le rendez-vous a commencé et une offre échue ne partent jamais. Un échec est repris après les attentes
/// configurées (trois essais), puis publié en <c>notification.delivery-failed</c> avec un code fermé et compté. Les journaux ne portent que des identifiants.
/// </summary>
public sealed class NotificationDeliveryService(
    IScheduledNotificationRepository scheduled,
    IPatientContactRepository contacts,
    IDisplayNameRepository names,
    INotificationPreferenceRepository preferences,
    IAppNotificationRepository applicationNotifications,
    ISmsDispatcher dispatcher,
    IOutboxWriter outbox,
    IUnitOfWork unitOfWork,
    IEstablishmentContextAccessor contextAccessor,
    TimeProvider clock,
    NotificationMetrics metrics,
    AppointmentNotificationOptions options,
    ILogger<NotificationDeliveryService> logger) : INotificationDelivery
{
    private const string SmsChannel = "sms";

    public async Task DispatchAsync(Guid scheduledNotificationId, CancellationToken cancellationToken = default) =>
        await ProcessAsync(1, scheduledNotificationId, cancellationToken);

    public Task<int> RunDueAsync(CancellationToken cancellationToken = default) => ProcessAsync(options.BatchSize, null, cancellationToken);

    private async Task<int> ProcessAsync(int limit, Guid? id, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var claimed = await scheduled.ClaimDueAsync(now, now + options.Lease, limit, id, cancellationToken);
        foreach (var notification in claimed)
        {
            try
            {
                await DeliverAsync(notification, now, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Le bail expire : l'envoi sera repris. Le message de l'exception n'est pas journalisé (il peut porter un numéro).
                logger.LogError("Delivery of notification {NotificationId} failed unexpectedly ({ExceptionType}).", notification.Id, exception.GetType().Name);
            }
        }

        return claimed.Count;
    }

    private async Task DeliverAsync(ScheduledNotification notification, DateTime now, CancellationToken cancellationToken)
    {
        if ((notification.Kind == NotificationKinds.Reminder && notification.Start <= now)
            || (notification.Kind == NotificationKinds.WaitlistOffer && notification.ExpiresAt <= now))
        {
            await AbandonAsync(notification, "obsolete", cancellationToken);
            return;
        }

        var contact = await contacts.GetAsync(notification.RecipientPatientId, cancellationToken);
        if (contact is { IsPurged: true })
        {
            await AbandonAsync(notification, "account deleted", cancellationToken);
            return;
        }

        if (notification.Kind == NotificationKinds.Reminder && !await RemindersEnabledAsync(notification.RecipientPatientId, cancellationToken))
        {
            await AbandonAsync(notification, "reminders disabled", cancellationToken);
            return;
        }

        if (contact is null)
        {
            await FailAsync(notification, DeliveryFailureReasons.InvalidRecipient, now, cancellationToken);
            return;
        }

        var text = await RenderAsync(notification, cancellationToken);
        try
        {
            await dispatcher.SendOnceAsync(
                notification.Id, notification.Kind, notification.RecipientPatientId.ToString(), notification.RecipientPatientId, contact.Phone, text, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            await FailAsync(notification, Classify(exception), now, cancellationToken);
            return;
        }

        using (contextAccessor.Use(null, notification.RecipientPatientId))
        {
            if (!await applicationNotifications.ExistsAsync(notification.Id, cancellationToken))
            {
                await applicationNotifications.AddAsync(
                    AppNotification.Create(
                        notification.RecipientPatientId, notification.Id, NotificationKinds.ToApplicationKind(notification.Kind), Title(notification.Kind), text, now,
                        notification.AppointmentId, notification.WaitlistOfferId),
                    cancellationToken);
            }

            notification.MarkSent(now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task<bool> RemindersEnabledAsync(Guid patientId, CancellationToken cancellationToken)
    {
        using (contextAccessor.Use(null, patientId))
            return (await preferences.GetAsync(patientId, cancellationToken))?.Reminders ?? true;
    }

    private async Task AbandonAsync(ScheduledNotification notification, string cause, CancellationToken cancellationToken)
    {
        notification.Cancel();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Notification {NotificationId} not sent: {Cause}.", notification.Id, cause);
    }

    private async Task FailAsync(ScheduledNotification notification, string reason, DateTime now, CancellationToken cancellationToken)
    {
        if (notification.RecordFailure(now, options.RetryDelays))
        {
            await outbox.EnqueueAsync(
                "notification.delivery-failed",
                new NotificationDeliveryFailedIntegrationEvent { NotificationId = notification.Id, Channel = SmsChannel, ReasonCode = reason },
                cancellationToken);
            metrics.DeliveryFailures.Add(1, new KeyValuePair<string, object?>("reason", reason), new KeyValuePair<string, object?>("channel", SmsChannel));
            logger.LogWarning("Notification {NotificationId} abandoned after {Attempts} attempts ({ReasonCode}).", notification.Id, notification.Attempts, reason);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static string Classify(Exception exception) => exception switch
    {
        SmsSendException send => send.ReasonCode,
        TimeoutException or OperationCanceledException => DeliveryFailureReasons.Timeout,
        IOException or SocketException or HttpRequestException => DeliveryFailureReasons.ProviderError,
        _ => DeliveryFailureReasons.Unknown
    };

    private async Task<string> RenderAsync(ScheduledNotification notification, CancellationToken cancellationToken)
    {
        var practitioner = (await names.GetAsync(notification.ProfessionalId, cancellationToken))?.Name ?? "votre praticien";
        var site = (await names.GetAsync(notification.SiteId, cancellationToken))?.Name ?? "votre etablissement";
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(options.TimeZone);
        var start = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(notification.Start, DateTimeKind.Utc), timeZone);
        return notification.Kind switch
        {
            NotificationKinds.Confirmation => SmsTemplates.AppointmentConfirmed(notification.Code, practitioner, site, start),
            NotificationKinds.Reminder => SmsTemplates.AppointmentReminder(notification.Code, practitioner, site, start),
            NotificationKinds.Cancellation => SmsTemplates.AppointmentCancelled(notification.Code, practitioner, site, start),
            NotificationKinds.Rescheduling => SmsTemplates.AppointmentRescheduled(notification.Code, practitioner, site, start),
            _ => SmsTemplates.WaitlistOffer(practitioner, site, start, $"{options.PatientWebBaseUrl.TrimEnd('/')}/rendez-vous/offre/{notification.WaitlistOfferId}")
        };
    }

    private static string Title(string kind) => kind switch
    {
        NotificationKinds.Confirmation => "Rendez-vous confirmé",
        NotificationKinds.Reminder => "Rappel de rendez-vous",
        NotificationKinds.Cancellation => "Rendez-vous annulé",
        NotificationKinds.Rescheduling => "Rendez-vous déplacé",
        _ => "Créneau disponible"
    };
}
