using Healthy.Compliance.Application;
using Healthy.Compliance.Application.Ports;
using Healthy.Compliance.Domain.Repositories;
using Healthy.Compliance.Infrastructure.Persistence;
using Healthy.Compliance.Infrastructure.Persistence.Repositories;
using Healthy.Compliance.Infrastructure.Storage;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.DomainEvents;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Infrastructure.Guardianships;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.Infrastructure.Resilience;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.IntegrationEvents.Payment;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Healthy.Compliance.Infrastructure;

/// <summary>Configuration de l'injection de dépendances de la couche Infrastructure.</summary>
public static class DependencyInjection
{
    /// <summary>Nom de la file de consommation de <c>staff.admin-action-recorded</c>.</summary>
    public const string StaffAuditQueue = "compliance.staff.admin-action-recorded";

    /// <summary>Nom de la file de consommation de <c>directory.admin-action-recorded</c>.</summary>
    public const string DirectoryAuditQueue = "compliance.directory.admin-action-recorded";

    /// <summary>Nom de la file de consommation de <c>patient.admin-action-recorded</c>.</summary>
    public const string PatientAuditQueue = "compliance.patient.admin-action-recorded";

    /// <summary>Nom de la file de consommation de <c>payment.admin-action-recorded</c>.</summary>
    public const string PaymentAuditQueue = "compliance.payment.admin-action-recorded";

    /// <summary>Nom de la file de consommation de <c>appointment.admin-action-recorded</c>.</summary>
    public const string AppointmentAuditQueue = "compliance.appointment.admin-action-recorded";

    /// <summary>
    /// Ajoute la base, l'unité de travail, l'outbox, les repositories, le stockage objet (<c>DocumentStore:Provider</c>) et les abonnements
    /// aux événements d'audit.
    /// </summary>
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services, IConfiguration configuration, IHostEnvironment? environment = null)
    {
        services.AddEstablishmentContextInfrastructure();
        services.AddCorrelationId();
        services.AddDbContext<ComplianceDbContext>((sp, options) =>
            options.UseNpgsql(
                configuration.GetConnectionString("DefaultConnection"),
                npgsqlOptions =>
                {
                    npgsqlOptions.MigrationsAssembly(typeof(ComplianceDbContext).Assembly.FullName);
                    npgsqlOptions.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(30), errorCodesToAdd: null);
                }).AddInterceptors(sp.GetRequiredService<EstablishmentRlsConnectionInterceptor>()));

        services.AddScoped<IUnitOfWork, ComplianceUnitOfWork>();
        services.AddScoped<IHasOutbox>(sp => sp.GetRequiredService<ComplianceDbContext>());
        services.AddScoped<IProcessedMessageStoreDbContext>(sp => sp.GetRequiredService<ComplianceDbContext>());
        services.AddScoped<IOutboxWriter, EfCoreOutboxWriter>();
        services.AddScoped<IOutboxStore>(sp => new EfCoreOutboxStore(sp.GetRequiredService<ComplianceDbContext>()));
        services.AddScoped<IVerificationDocumentRepository, VerificationDocumentRepository>();
        services.AddScoped<IAdminAuditRepository, AdminAuditRepository>();
        services.AddScoped<IConsentRepository, ConsentRepository>();
        services.AddScoped<ICoverageCatalogRepository, CoverageCatalogRepository>();
        services.AddOptions<ConsentOptions>().Bind(configuration.GetSection(ConsentOptions.SectionName));
        services.AddSingleton<IConsentCatalog, ConfigurationConsentCatalog>();
        services.AddGuardianshipProjection<ComplianceDbContext>();
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.AddSingleton<IMessagePublisher, RabbitMQMessagePublisher>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddApplicationRetryPipeline(configuration);
        services.AddOutboxProcessor(configuration);

        AddDocumentStore(services, configuration, environment);

        services.AddIntegrationEventConsumer(config => config
            .AddSubscription<StaffAdminActionRecordedIntegrationEvent>(StaffAuditQueue, "staff.admin-action-recorded")
            .AddSubscription<DirectoryAdminActionRecordedIntegrationEvent>(DirectoryAuditQueue, "directory.admin-action-recorded")
            .AddSubscription<PatientAdminActionRecordedIntegrationEvent>(PatientAuditQueue, "patient.admin-action-recorded")
            .AddSubscription<PaymentAdminActionRecordedIntegrationEvent>(PaymentAuditQueue, "payment.admin-action-recorded")
            .AddSubscription<Healthy.Shared.IntegrationEvents.Appointment.AppointmentAdminActionRecordedIntegrationEvent>(AppointmentAuditQueue, "appointment.admin-action-recorded")
            .AddGuardianshipSubscriptions("compliance"));

        return services;
    }

    private static void AddDocumentStore(IServiceCollection services, IConfiguration configuration, IHostEnvironment? environment)
    {
        services.AddOptions<DocumentStoreOptions>().Bind(configuration.GetSection(DocumentStoreOptions.SectionName));

        var provider = configuration[$"{DocumentStoreOptions.SectionName}:Provider"] ?? "S3";
        if (string.Equals(provider, "Simulator", StringComparison.OrdinalIgnoreCase))
        {
            if (environment?.IsProduction() == true)
                throw new InvalidOperationException("DocumentStore:Provider 'Simulator' is not allowed in the Production environment.");

            services.AddSingleton<SimulatorDocumentStore>();
            services.AddSingleton<IDocumentStore>(sp => sp.GetRequiredService<SimulatorDocumentStore>());
        }
        else if (string.Equals(provider, "S3", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<S3DocumentStore>();
            services.AddSingleton<IDocumentStore>(sp => sp.GetRequiredService<S3DocumentStore>());
            services.AddHostedService<DocumentBucketInitializer>();
        }
        else
        {
            throw new InvalidOperationException($"Unknown DocumentStore:Provider '{provider}': expected 'S3' or 'Simulator'.");
        }
    }
}
