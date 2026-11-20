using Healthy.Notification.Domain.Repositories;
using Healthy.Notification.Infrastructure.Persistence;
using Healthy.Notification.Infrastructure.Persistence.Repositories;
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
/// Dependency injection configuration for the Infrastructure layer.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Adds infrastructure services to the service collection.
    /// </summary>
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDbContext<NotificationDbContext>(options =>
            options.UseNpgsql(
                configuration.GetConnectionString("DefaultConnection"),
                npgsqlOptions =>
                {
                    npgsqlOptions.MigrationsAssembly(typeof(NotificationDbContext).Assembly.FullName);
                    npgsqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(30),
                        errorCodesToAdd: null);
                }));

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
            .AddSubscription<AppointmentNoShowIntegrationEvent>("notification.appointment.noshow", "appointment.noshow")
            // Provisoire (itération 02, tâche 6) : D7 refuse le magasin en mémoire par défaut. Le magasin durable (DbContext implémentant
            // IProcessedMessageStoreDbContext) arrive avec la tâche 9 ; cette ligne disparaît alors.
            .WithProcessedMessageStore<ProcessedMessageStoreInMemory>());

        return services;
    }
}
