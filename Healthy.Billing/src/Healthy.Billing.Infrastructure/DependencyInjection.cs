using Healthy.Billing.Application.IntegrationEvents;
using Healthy.Billing.Domain.Repositories;
using Healthy.Billing.Infrastructure.Persistence;
using Healthy.Billing.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.DomainEvents;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.Infrastructure.Resilience;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Billing.Infrastructure;

/// <summary>
/// Configuration de l'injection de dépendances de la couche Infrastructure.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Ajoute les services d'infrastructure (base de données, unité de travail, outbox, repository, messagerie) à la collection de services.
    /// </summary>
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddEstablishmentContextInfrastructure();
        // L'outbox complète CorrelationId de l'enveloppe des événements (D7) : l'accesseur doit être résoluble hors du pipeline de l'API (tests, consommateurs).
        services.AddCorrelationId();
        services.AddDbContext<BillingDbContext>((sp, options) =>
            options.UseNpgsql(
                configuration.GetConnectionString("DefaultConnection"),
                npgsqlOptions =>
                {
                    npgsqlOptions.MigrationsAssembly(typeof(BillingDbContext).Assembly.FullName);
                    npgsqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(30),
                        errorCodesToAdd: null);
                }).AddInterceptors(sp.GetRequiredService<EstablishmentRlsConnectionInterceptor>()));

        services.AddScoped<IUnitOfWork, BillingUnitOfWork>();
        services.AddScoped<IHasOutbox>(sp => sp.GetRequiredService<BillingDbContext>());
        services.AddScoped<IProcessedMessageStoreDbContext>(sp => sp.GetRequiredService<BillingDbContext>());
        services.AddScoped<IOutboxWriter, EfCoreOutboxWriter>();
        services.AddScoped<IOutboxStore>(sp => new EfCoreOutboxStore(sp.GetRequiredService<BillingDbContext>()));
        services.AddScoped<IInvoiceRepository, InvoiceRepository>();
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.AddSingleton<IMessagePublisher, RabbitMQMessagePublisher>();
        services.AddApplicationRetryPipeline(configuration);
        services.AddOutboxProcessor(configuration);

        // Integration event consumption: Billing reacts to appointment lifecycle
        services.AddScoped<IIntegrationEventHandler<AppointmentCompletedIntegrationEvent>, AppointmentCompletedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<AppointmentCancelledIntegrationEvent>, AppointmentCancelledIntegrationEventHandler>();
        services.AddIntegrationEventConsumer(config => config
            .AddSubscription<AppointmentCompletedIntegrationEvent>("billing.appointment.completed", "appointment.completed")
            .AddSubscription<AppointmentCancelledIntegrationEvent>("billing.appointment.cancelled", "appointment.cancelled")
            .WithProcessedMessageStore<ProcessedMessageStoreEfCore>());

        return services;
    }
}
