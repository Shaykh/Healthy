using Healthy.MedicalRecords.Application.IntegrationEvents;
using Healthy.MedicalRecords.Domain.Repositories;
using Healthy.MedicalRecords.Infrastructure.Persistence;
using Healthy.MedicalRecords.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.DomainEvents;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.Infrastructure.Resilience;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.MedicalRecords.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddEstablishmentContextInfrastructure();
        // L'outbox complète CorrelationId de l'enveloppe des événements (D7) : l'accesseur doit être résoluble hors du pipeline de l'API (tests, consommateurs).
        services.AddCorrelationId();
        services.AddDbContext<MedicalRecordDbContext>((sp, options) =>
            options.UseNpgsql(
                configuration.GetConnectionString("DefaultConnection"),
                npgsqlOptions =>
                {
                    npgsqlOptions.MigrationsAssembly(typeof(MedicalRecordDbContext).Assembly.FullName);
                    npgsqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(30),
                        errorCodesToAdd: null);
                }).AddInterceptors(sp.GetRequiredService<EstablishmentRlsConnectionInterceptor>()));

        services.AddScoped<IUnitOfWork, MedicalRecordUnitOfWork>();
        services.AddScoped<IHasOutbox>(sp => sp.GetRequiredService<MedicalRecordDbContext>());
        services.AddScoped<IProcessedMessageStoreDbContext>(sp => sp.GetRequiredService<MedicalRecordDbContext>());
        services.AddScoped<IOutboxWriter, EfCoreOutboxWriter>();
        services.AddScoped<IOutboxStore>(sp => new EfCoreOutboxStore(sp.GetRequiredService<MedicalRecordDbContext>()));
        services.AddScoped<IMedicalRecordRepository, MedicalRecordRepository>();
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.AddSingleton<IMessagePublisher, RabbitMQMessagePublisher>();
        services.AddApplicationRetryPipeline(configuration);
        services.AddOutboxProcessor(configuration);

        // Integration event consumption: MedicalRecords reacts to patient.created
        services.AddScoped<IIntegrationEventHandler<PatientCreatedIntegrationEvent>, PatientCreatedIntegrationEventHandler>();
        services.AddIntegrationEventConsumer(config => config
            .AddSubscription<PatientCreatedIntegrationEvent>("medicalrecords.patient.created", "patient.created"));

        return services;
    }
}
