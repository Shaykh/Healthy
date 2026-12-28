using System.Net.Sockets;
using Healthy.Notification.Application.Sms;
using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Repositories;
using Healthy.Notification.Domain.Scheduling;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Notification;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Healthy.Notification.Application.Appointments;

/// <summary>
/// Envoi des SMS planifiés (D11) : prend le lot sous bail (<c>SKIP LOCKED</c>) puis traite chaque envoi dans <b>sa propre portée</b>, donc son propre contexte de base : l'échec
/// d'écriture d'un envoi (ligne supprimée par la purge d'un compte, par exemple) ne contamine pas les suivants. Les journaux ne portent que des identifiants.
/// </summary>
public sealed class NotificationDeliveryService(
    IScheduledNotificationRepository scheduled,
    IServiceScopeFactory scopeFactory,
    TimeProvider clock,
    AppointmentNotificationOptions options,
    ILogger<NotificationDeliveryService> logger) : INotificationDelivery
{
    public async Task DispatchAsync(Guid scheduledNotificationId, CancellationToken cancellationToken = default) =>
        await ProcessAsync(1, scheduledNotificationId, cancellationToken);

    public Task<int> RunDueAsync(CancellationToken cancellationToken = default) => ProcessAsync(options.BatchSize, null, cancellationToken);

    private async Task<int> ProcessAsync(int limit, Guid? id, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var claimed = await scheduled.ClaimDueAsync(now, EventTime.Truncate(now + options.Lease), limit, id, cancellationToken);
        // Bail de chaque envoi relevé à la prise : il prouve ensuite qu'aucune autre instance ne l'a repris.
        foreach (var (notificationId, lease) in claimed.Select(n => (n.Id, n.NextAttemptAt)).ToList())
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<ScheduledNotificationSender>().SendAsync(notificationId, lease, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Le bail expire : l'envoi sera repris. Le message de l'exception n'est pas journalisé (il peut porter un numéro).
                logger.LogError("Delivery of notification {NotificationId} failed unexpectedly ({ExceptionType}).", notificationId, exception.GetType().Name);
            }
        }

        return claimed.Count;
    }
}

/// <summary>
/// Traitement d'un envoi planifié, dans une portée qui lui est propre. Le statut et le bail sont relus et le bail prolongé avant l'envoi ; l'appel au fournisseur est borné à la
/// moitié du bail. Le texte est rendu à l'envoi, puis la notification de l'application de même contenu est créée (US-046). La préférence <c>reminders</c> est lue <b>à l'envoi</b> ;
/// un rappel dont le rendez-vous a commencé et une offre échue ne partent jamais. Les natures <see cref="NotificationKinds.IsInApplicationOnly"/> ne produisent que la
/// notification de l'application, sans numéro ni SMS. Un échec est repris après les attentes configurées (trois essais), puis publié en
/// <c>notification.delivery-failed</c> avec un code fermé et compté.
/// </summary>
public sealed class ScheduledNotificationSender(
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
    ILogger<ScheduledNotificationSender> logger)
{
    private const string SmsChannel = "sms";

    /// <summary>Envoie l'envoi <paramref name="scheduledNotificationId"/> s'il est toujours en attente et sous le bail <paramref name="lease"/>.</summary>
    public async Task SendAsync(Guid scheduledNotificationId, DateTime lease, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var notification = await scheduled.RenewLeaseAsync(scheduledNotificationId, lease, EventTime.Truncate(now + options.Lease), cancellationToken);
        if (notification is null)
        {
            logger.LogInformation("Notification {NotificationId} skipped: no longer pending, or leased by another pass.", scheduledNotificationId);
            return;
        }

        await DeliverAsync(notification, now, cancellationToken);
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

        if (NotificationKinds.IsInApplicationOnly(notification.Kind))
        {
            await RecordAsync(notification, await RenderAsync(notification, cancellationToken), now, cancellationToken);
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
        using var sendTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        sendTimeout.CancelAfter(options.Lease / 2);
        try
        {
            await dispatcher.SendOnceAsync(
                notification.Id, notification.Kind, notification.RecipientPatientId.ToString(), notification.RecipientPatientId, contact.Phone, text, sendTimeout.Token);
        }
        catch (SmsRecordException exception)
        {
            // Le SMS est parti : ce n'est pas un échec d'envoi. La trace reste en attente dans le contexte et part avec l'écriture ci-dessous.
            logger.LogError("SMS of notification {NotificationId} sent but not recorded ({ExceptionType}); writing again.", notification.Id, exception.InnerException?.GetType().Name);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            await FailAsync(notification, Classify(exception), now, cancellationToken);
            return;
        }

        // Le SMS est parti : l'arrêt du service n'interrompt plus les écritures.
        await RecordAsync(notification, text, now, CancellationToken.None);
    }

    /// <summary>Crée la notification de l'application (une seule par envoi) et clôt l'envoi.</summary>
    private async Task RecordAsync(ScheduledNotification notification, string text, DateTime now, CancellationToken recording)
    {
        using (contextAccessor.Use(null, notification.RecipientPatientId))
        {
            if (!await applicationNotifications.ExistsAsync(notification.Id, recording))
            {
                await applicationNotifications.AddAsync(
                    AppNotification.Create(
                        notification.RecipientPatientId, notification.Id, NotificationKinds.ToApplicationKind(notification.Kind), Title(notification.Kind), text, now,
                        notification.AppointmentId, notification.WaitlistOfferId),
                    recording);
            }

            notification.MarkSent(now);
            await unitOfWork.SaveChangesAsync(recording);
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
            NotificationKinds.PaymentFailed => AppMessages.PaymentFailed(notification.Code),
            NotificationKinds.AppointmentExpired => AppMessages.AppointmentExpired(notification.Code),
            NotificationKinds.RefundCancellation => SmsTemplates.PaymentRefunded(RefundCauses.Cancellation, notification.Code, notification.AmountXof ?? 0),
            NotificationKinds.RefundUnappliedPayment => SmsTemplates.PaymentRefunded(RefundCauses.UnappliedPayment, notification.Code, notification.AmountXof ?? 0),
            NotificationKinds.RefundManual => SmsTemplates.PaymentRefunded(RefundCauses.Manual, notification.Code, notification.AmountXof ?? 0),
            NotificationKinds.Confirmation => SmsTemplates.AppointmentConfirmed(notification.Code, practitioner, site, start),
            NotificationKinds.Reminder => SmsTemplates.AppointmentReminder(notification.Code, practitioner, site, start),
            NotificationKinds.Cancellation or NotificationKinds.CancellationInApplicationOnly => SmsTemplates.AppointmentCancelled(notification.Code, practitioner, site, start),
            NotificationKinds.Rescheduling => SmsTemplates.AppointmentRescheduled(notification.Code, practitioner, site, start),
            _ => SmsTemplates.WaitlistOffer(practitioner, site, start, $"{options.PatientWebBaseUrl.TrimEnd('/')}/rendez-vous/offre/{notification.WaitlistOfferId}")
        };
    }

    private static string Title(string kind) => kind switch
    {
        NotificationKinds.Confirmation => "Rendez-vous confirmé",
        NotificationKinds.Reminder => "Rappel de rendez-vous",
        NotificationKinds.Cancellation or NotificationKinds.CancellationInApplicationOnly => "Rendez-vous annulé",
        NotificationKinds.PaymentFailed => "Paiement échoué",
        NotificationKinds.AppointmentExpired => "Réservation expirée",
        NotificationKinds.RefundCancellation or NotificationKinds.RefundUnappliedPayment or NotificationKinds.RefundManual => "Remboursement effectué",
        NotificationKinds.Rescheduling => "Rendez-vous déplacé",
        _ => "Créneau disponible"
    };
}
