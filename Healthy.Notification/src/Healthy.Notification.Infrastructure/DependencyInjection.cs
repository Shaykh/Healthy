using Healthy.Notification.Domain.Repositories;
using Healthy.Notification.Infrastructure.Persistence;
using Healthy.Notification.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Resilience;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Billing;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Notification.Infrastructure;

/// <summary>
/// Configuration de l'injection de dépendances de la couche Infrastructure.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Ajoute les services d'infrastructure (base de données, repository, idempotence des messages, abonnements aux événements d'intégration) à la collection de services.
    /// </summary>
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration)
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
            .AddSubscription<AppointmentNoShowIntegrationEvent>("notification.appointment.noshow", "appointment.noshow"));

        return services;
    }
}
