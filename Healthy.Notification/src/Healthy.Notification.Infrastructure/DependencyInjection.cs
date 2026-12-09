using Healthy.Notification.Application.Email;
using Healthy.Notification.Domain.Repositories;
using Healthy.Notification.Infrastructure.Email;
using Healthy.Notification.Infrastructure.Persistence;
using Healthy.Notification.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Resilience;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Billing;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Healthy.Notification.Infrastructure;

/// <summary>
/// Configuration de l'injection de dépendances de la couche Infrastructure.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Ajoute les services d'infrastructure (base de données, repositories, e-mails (<c>Email:Provider</c>), idempotence des messages, abonnements aux événements d'intégration) à la collection de services.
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
        services.AddSingleton<IVerificationTeamAddress>(new VerificationTeamAddress(configuration));
        AddEmailSender(services, configuration, environment);
        services.AddApplicationRetryPipeline(configuration);

        // Integration event consumption: Notification service reacts to patient, billing, and appointment events
        services.AddIntegrationEventConsumer(config => config
            .AddSubscription<PatientCreatedIntegrationEvent>("notification.patient.created", "patient.created")
            .AddSubscription<InvoiceCreatedIntegrationEvent>("notification.billing.invoice.created", "billing.invoice.created")
            .AddSubscription<AppointmentCancelledIntegrationEvent>("notification.appointment.cancelled", "appointment.cancelled")
            .AddSubscription<AppointmentCompletedIntegrationEvent>("notification.appointment.completed", "appointment.completed")
            .AddSubscription<AppointmentCreatedIntegrationEvent>("notification.appointment.created", "appointment.created")
            .AddSubscription<AppointmentConfirmedIntegrationEvent>("notification.appointment.confirmed", "appointment.confirmed")
            .AddSubscription<AppointmentRescheduledIntegrationEvent>("notification.appointment.rescheduled", "appointment.rescheduled")
            .AddSubscription<AppointmentNoShowIntegrationEvent>("notification.appointment.noshow", "appointment.noshow")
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
            .AddSubscription<EstablishmentSuspendedIntegrationEvent>("notification.directory.establishment-suspended", "directory.establishment-suspended"));

        return services;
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
