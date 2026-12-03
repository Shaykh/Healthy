using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.Infrastructure.Persistence;
using Healthy.Appointment.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.DomainEvents;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.Infrastructure.Resilience;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Appointment.Infrastructure;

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
        services.AddDbContext<AppointmentDbContext>((sp, options) =>
            options.UseNpgsql(
                configuration.GetConnectionString("DefaultConnection"),
                npgsqlOptions =>
                {
                    npgsqlOptions.MigrationsAssembly(typeof(AppointmentDbContext).Assembly.FullName);
                    npgsqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(30),
                        errorCodesToAdd: null);
                }).AddInterceptors(sp.GetRequiredService<EstablishmentRlsConnectionInterceptor>()));

        services.AddScoped<IUnitOfWork, AppointmentUnitOfWork>();
        services.AddScoped<IHasOutbox>(sp => sp.GetRequiredService<AppointmentDbContext>());
        services.AddScoped<IOutboxWriter, EfCoreOutboxWriter>();
        services.AddScoped<IOutboxStore>(sp => new EfCoreOutboxStore(sp.GetRequiredService<AppointmentDbContext>()));
        services.AddScoped<IAppointmentRepository, AppointmentRepository>();
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.AddSingleton<IMessagePublisher, RabbitMQMessagePublisher>();
        services.AddApplicationRetryPipeline(configuration);
        services.AddOutboxProcessor(configuration);

        return services;
    }
}
