using Healthy.Notification.Application.Appointments;
using Healthy.Notification.Application.Email;
using Healthy.Notification.Application.Sms;
using Healthy.Notification.Domain.Repositories;
using Healthy.Notification.Infrastructure.Delivery;
using Healthy.Notification.Infrastructure.Email;
using Healthy.Notification.Infrastructure.Persistence;
using Healthy.Notification.Infrastructure.Persistence.Repositories;
using Healthy.Notification.Infrastructure.Sms;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.Infrastructure.Resilience;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Billing;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.IntegrationEvents.Payment;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry.Metrics;

namespace Healthy.Notification.Infrastructure;

/// <summary>
/// Configuration de l'injection de dépendances de la couche Infrastructure.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Ajoute les services d'infrastructure (base de données, repositories, e-mails (<c>Email:Provider</c>), SMS (<c>Sms:Provider</c>), idempotence des messages, abonnements aux événements d'intégration) à la collection de services.
    /// </summary>
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment? environment = null)
    {
        services.AddEstablishmentContextInfrastructure();
        services.AddDbContext<NotificationDbContext>((sp, options) =>
            options.UseNpgsql(
                configuration.GetConnectionString("DefaultConnection"),
                npgsqlOptions =>
                {
                    npgsqlOptions.MigrationsAssembly(typeof(NotificationDbContext).Assembly.FullName);
                    npgsqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(30),
                        errorCodesToAdd: null);
                }).AddInterceptors(sp.GetRequiredService<EstablishmentRlsConnectionInterceptor>()));

        services.AddScoped<IProcessedMessageStoreDbContext>(sp => sp.GetRequiredService<NotificationDbContext>());
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IUnitOfWork, NotificationUnitOfWork>();
        services.AddScoped<IEmailProjectionRepository, EmailProjectionRepository>();
        services.AddScoped<IEmailDeliveryRepository, EmailDeliveryRepository>();
        services.AddScoped<IPatientContactRepository, PatientContactRepository>();
        AddAppointmentNotifications(services, configuration);
        services.AddSingleton<IVerificationTeamAddress>(new VerificationTeamAddress(configuration));
        AddEmailSender(services, configuration, environment);
        AddSmsSender(services, configuration, environment);
        services.AddApplicationRetryPipeline(configuration);

        // Integration event consumption: Notification service reacts to patient, billing, and appointment events
        services.AddIntegrationEventConsumer(config => config
            .AddSubscription<PatientCreatedIntegrationEvent>("notification.patient.created", "patient.created")
            .AddSubscription<InvoiceCreatedIntegrationEvent>("notification.billing.invoice.created", "billing.invoice.created")
            // E-mails de la plateforme (itération 12, D8)
            .AddSubscription<ProfessionalRegisteredIntegrationEvent>("notification.staff.professional-registered", "staff.professional-registered")
            .AddSubscription<ProfessionalSubmittedIntegrationEvent>("notification.staff.professional-submitted", "staff.professional-submitted")
            .AddSubscription<ProfessionalVerifiedIntegrationEvent>("notification.staff.professional-verified", "staff.professional-verified")
            .AddSubscription<ProfessionalRejectedIntegrationEvent>("notification.staff.professional-rejected", "staff.professional-rejected")
            .AddSubscription<ProfessionalSuspendedIntegrationEvent>("notification.staff.professional-suspended", "staff.professional-suspended")
            .AddSubscription<MembershipChangedIntegrationEvent>("notification.staff.membership-changed", "staff.membership-changed")
            .AddSubscription<MemberInvitedIntegrationEvent>("notification.staff.member-invited", "staff.member-invited")
            .AddSubscription<EstablishmentSubmittedIntegrationEvent>("notification.directory.establishment-submitted", "directory.establishment-submitted")
            .AddSubscription<EstablishmentVerifiedIntegrationEvent>("notification.directory.establishment-verified", "directory.establishment-verified")
            .AddSubscription<EstablishmentRejectedIntegrationEvent>("notification.directory.establishment-rejected", "directory.establishment-rejected")
            .AddSubscription<EstablishmentSuspendedIntegrationEvent>("notification.directory.establishment-suspended", "directory.establishment-suspended")
            // SMS de la plateforme (itération 13, D8)
            .AddSubscription<PatientRegisteredIntegrationEvent>("notification.patient.registered", "patient.registered")
            .AddSubscription<PatientPhoneChangedIntegrationEvent>("notification.patient.phone-changed", "patient.phone-changed")
            .AddSubscription<PatientDeletionRequestedIntegrationEvent>("notification.patient.deletion-requested", "patient.deletion-requested")
            .AddSubscription<PatientAccountDeletedIntegrationEvent>("notification.patient.account-deleted", "patient.account-deleted")
            // Notifications de rendez-vous (itération 16, D11)
            .AddSubscription<AppointmentBookedIntegrationEvent>("notification.appointment.booked", "appointment.booked")
            .AddSubscription<AppointmentCancelledV2IntegrationEvent>("notification.appointment.cancelled.v2", "appointment.cancelled.v2")
            .AddSubscription<AppointmentRescheduledV2IntegrationEvent>("notification.appointment.rescheduled.v2", "appointment.rescheduled.v2")
            .AddSubscription<SlotReleasedIntegrationEvent>("notification.appointment.slot-released", "appointment.slot-released")
            .AddSubscription<EstablishmentSettingsChangedIntegrationEvent>("notification.directory.establishment-settings-changed", "directory.establishment-settings-changed")
            .AddSubscription<SiteChangedIntegrationEvent>("notification.directory.site-changed", "directory.site-changed")
            .AddSubscription<ProfessionalProfileChangedIntegrationEvent>("notification.staff.professional-profile-changed", "staff.professional-profile-changed")
            // Paiement en ligne (itération 17, D12)
            .AddSubscription<PaymentFailedIntegrationEvent>("notification.payment.failed", "payment.failed")
            .AddSubscription<PaymentRefundedIntegrationEvent>("notification.payment.refunded", "payment.refunded")
            .AddSubscription<AppointmentExpiredIntegrationEvent>("notification.appointment.expired", "appointment.expired"));

        return services;
    }

    private static void AddAppointmentNotifications(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IScheduledNotificationRepository, ScheduledNotificationRepository>();
        services.AddScoped<IAppointmentScheduleRepository, AppointmentScheduleRepository>();
        services.AddScoped<IReminderSettingsRepository, ReminderSettingsRepository>();
        services.AddScoped<IDisplayNameRepository, DisplayNameRepository>();
        services.AddScoped<IAppNotificationRepository, AppNotificationRepository>();
        services.AddScoped<INotificationPreferenceRepository, NotificationPreferenceRepository>();

        services.AddScoped<IHasOutbox>(sp => sp.GetRequiredService<NotificationDbContext>());
        services.AddScoped<IOutboxWriter, EfCoreOutboxWriter>();
        services.AddScoped<IOutboxStore>(sp => new EfCoreOutboxStore(sp.GetRequiredService<NotificationDbContext>()));
        services.AddSingleton<IMessagePublisher, RabbitMQMessagePublisher>();
        services.AddOutboxProcessor(configuration);

        var options = new AppointmentNotificationOptions();
        var section = configuration.GetSection("Notification");
        options.PatientWebBaseUrl = section["PatientWebBaseUrl"] is { Length: > 0 } url ? url : options.PatientWebBaseUrl;
        options.TimeZone = section["TimeZone"] is { Length: > 0 } zone ? zone : options.TimeZone;
        var delays = section.GetSection("Delivery:RetryDelays").Get<TimeSpan[]>();
        if (delays is { Length: > 0 })
            options.RetryDelays = delays;
        services.AddSingleton(options);

        services.ConfigureOpenTelemetryMeterProvider(builder => builder.AddMeter(NotificationMetrics.MeterName));

        // Envois échus (rappels et reprises) : désactivable par Notification:Delivery:Enabled=false (tests, instance de maintenance).
        if (configuration.GetValue("Notification:Delivery:Enabled", true))
            services.AddHostedService<NotificationDeliveryHostedService>();
    }

    /// <summary>
    /// Enregistre l'adaptateur de SMS : <c>Mailpit</c> (défaut, dépôt dans Mailpit par SMTP) ou <c>Simulator</c> (mémoire), tous deux refusés en Production. Aucun adaptateur HTTP
    /// d'agrégateur à l'itération 13 : tout autre fournisseur est refusé au démarrage.
    /// </summary>
    private static void AddSmsSender(IServiceCollection services, IConfiguration configuration, IHostEnvironment? environment)
    {
        services.AddOptions<SmsOptions>().Bind(configuration.GetSection(SmsOptions.SectionName));

        var provider = configuration[$"{SmsOptions.SectionName}:Provider"] ?? "Mailpit";
        var failureMode = configuration[$"{SmsOptions.SectionName}:FailureMode"];
        if (!string.IsNullOrEmpty(failureMode) && !string.Equals(failureMode, "none", StringComparison.OrdinalIgnoreCase))
        {
            if (environment?.IsProduction() == true)
                throw new InvalidOperationException("Sms:FailureMode is not allowed in the Production environment.");
            if (!FailingSmsSender.Modes.Contains(failureMode))
                throw new InvalidOperationException($"Unknown Sms:FailureMode '{failureMode}': expected 'none', {string.Join(", ", FailingSmsSender.Modes.Select(m => $"'{m}'"))}.");

            services.AddSingleton<ISmsSender>(new FailingSmsSender(failureMode));
            return;
        }
        if (string.Equals(provider, "Simulator", StringComparison.OrdinalIgnoreCase))
        {
            if (environment?.IsProduction() == true)
                throw new InvalidOperationException("Sms:Provider 'Simulator' is not allowed in the Production environment.");

            services.AddSingleton<SimulatorSmsSender>();
            services.AddSingleton<ISmsSender>(sp => sp.GetRequiredService<SimulatorSmsSender>());
        }
        else if (string.Equals(provider, "Mailpit", StringComparison.OrdinalIgnoreCase))
        {
            if (environment?.IsProduction() == true)
                throw new InvalidOperationException("Sms:Provider 'Mailpit' is not allowed in the Production environment.");

            services.AddSingleton<ISmsSender, MailpitSmsSender>();
        }
        else
        {
            throw new InvalidOperationException($"Unknown Sms:Provider '{provider}': expected 'Mailpit' or 'Simulator' (no HTTP aggregator adapter yet).");
        }
    }

    private static void AddEmailSender(IServiceCollection services, IConfiguration configuration, IHostEnvironment? environment)
    {
        services.AddOptions<EmailOptions>().Bind(configuration.GetSection(EmailOptions.SectionName));

        var provider = configuration[$"{EmailOptions.SectionName}:Provider"] ?? "Smtp";
        if (string.Equals(provider, "Simulator", StringComparison.OrdinalIgnoreCase))
        {
            if (environment?.IsProduction() == true)
                throw new InvalidOperationException("Email:Provider 'Simulator' is not allowed in the Production environment.");

            services.AddSingleton<SimulatorEmailSender>();
            services.AddSingleton<IEmailSender>(sp => sp.GetRequiredService<SimulatorEmailSender>());
        }
        else if (string.Equals(provider, "Smtp", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IEmailSender, SmtpEmailSender>();
        }
        else
        {
            throw new InvalidOperationException($"Unknown Email:Provider '{provider}': expected 'Smtp' or 'Simulator'.");
        }
    }
}
