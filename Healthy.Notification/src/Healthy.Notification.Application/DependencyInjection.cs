using System.Reflection;
using FluentValidation;
using Healthy.Notification.Application.Appointments;
using Healthy.Notification.Application.Email;
using Healthy.Notification.Application.IntegrationEvents;
using Healthy.Notification.Application.Sms;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Billing;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.IntegrationEvents.Payment;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Healthy.Notification.Application;

/// <summary>
/// Configuration de l'injection de dépendances de la couche Application.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Ajoute les services applicatifs (validateurs FluentValidation, handlers CQRS et handlers d'événements d'intégration) à la collection de services.
    /// </summary>
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());

        services.AddCqrsHandlers(Assembly.GetExecutingAssembly());

        // Integration event handlers
        services.AddScoped<IIntegrationEventHandler<PatientCreatedIntegrationEvent>, PatientCreatedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<InvoiceCreatedIntegrationEvent>, InvoiceCreatedIntegrationEventHandler>();

        // E-mails (D8) : projections, alertes à l'équipe de vérification et envoi dédupliqué
        services.AddScoped<IEmailDispatcher, EmailDispatcher>();
        services.AddScoped<IIntegrationEventHandler<ProfessionalRegisteredIntegrationEvent>, ProfessionalRegisteredIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<MemberInvitedIntegrationEvent>, MemberInvitedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<ProfessionalVerifiedIntegrationEvent>, ProfessionalVerifiedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<ProfessionalRejectedIntegrationEvent>, ProfessionalRejectedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<ProfessionalSuspendedIntegrationEvent>, ProfessionalSuspendedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<ProfessionalSubmittedIntegrationEvent>, ProfessionalSubmittedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<MembershipChangedIntegrationEvent>, MembershipChangedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<EstablishmentVerifiedIntegrationEvent>, EstablishmentVerifiedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<EstablishmentRejectedIntegrationEvent>, EstablishmentRejectedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<EstablishmentSuspendedIntegrationEvent>, EstablishmentSuspendedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<EstablishmentSubmittedIntegrationEvent>, EstablishmentSubmittedIntegrationEventHandler>();

        // SMS (itération 13, D8) : projection du téléphone et envoi dédupliqué
        services.AddScoped<ISmsDispatcher, SmsDispatcher>();
        services.AddScoped<IIntegrationEventHandler<PatientRegisteredIntegrationEvent>, PatientRegisteredIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<PatientPhoneChangedIntegrationEvent>, PatientPhoneChangedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<PatientDeletionRequestedIntegrationEvent>, PatientDeletionRequestedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<PatientAccountDeletedIntegrationEvent>, PatientAccountDeletedIntegrationEventHandler>();

        // Notifications de rendez-vous (itération 16, D11)
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<AppointmentNotificationOptions>();
        services.AddSingleton<NotificationMetrics>();
        services.AddScoped<INotificationDelivery, NotificationDeliveryService>();
        services.AddScoped<ScheduledNotificationSender>();
        services.AddScoped<IIntegrationEventHandler<AppointmentBookedIntegrationEvent>, AppointmentBookedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<AppointmentCancelledV2IntegrationEvent>, AppointmentCancelledIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<AppointmentRescheduledV2IntegrationEvent>, AppointmentRescheduledIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<SlotReleasedIntegrationEvent>, SlotReleasedIntegrationEventHandler>();
        // Paiement en ligne (itération 17, D12)
        services.AddScoped<IIntegrationEventHandler<PaymentFailedIntegrationEvent>, PaymentFailedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<PaymentRefundedIntegrationEvent>, PaymentRefundedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<AppointmentExpiredIntegrationEvent>, AppointmentExpiredIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<EstablishmentSettingsChangedIntegrationEvent>, EstablishmentReminderSettingsChangedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<SiteChangedIntegrationEvent>, SiteNameChangedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<ProfessionalProfileChangedIntegrationEvent>, ProfessionalNameChangedIntegrationEventHandler>();

        return services;
    }
}
