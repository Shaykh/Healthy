using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Application.Mappings;
using Healthy.Directory.Domain.Repositories;
using Healthy.Directory.Infrastructure.Persistence;
using Healthy.Directory.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.Infrastructure.Resilience;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Compliance;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Directory.Infrastructure;

/// <summary>Configuration de l'injection de dépendances de la couche Infrastructure de Directory.</summary>
public static class DependencyInjection
{
    /// <summary>Nom de la chaîne de connexion du rôle système <c>healthy_directory_system</c> (D3), réservée au <see cref="DirectorySystemDbContext"/>.</summary>
    public const string SystemConnectionStringName = "DirectorySystem";

    /// <summary>
    /// Ajoute la base (rôle applicatif soumis à la RLS), le contexte système en lecture seule, l'outbox, les dépôts et les abonnements aux événements
    /// de Staff et de Compliance (D10, RG-012).
    /// </summary>
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddEstablishmentContextInfrastructure();
        services.AddCorrelationId();
        services.Configure<OnlinePaymentOptions>(configuration.GetSection(OnlinePaymentOptions.SectionName));
        services.AddDbContext<DirectoryDbContext>((sp, options) =>
            options.UseNpgsql(
                configuration.GetConnectionString("DefaultConnection"),
                npgsqlOptions =>
                {
                    npgsqlOptions.MigrationsAssembly(typeof(DirectoryDbContext).Assembly.FullName);
                    npgsqlOptions.UseNetTopologySuite();
                    npgsqlOptions.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(30), errorCodesToAdd: null);
                }).AddInterceptors(sp.GetRequiredService<EstablishmentRlsConnectionInterceptor>()));

        // La chaîne du rôle système est lue à la création du contexte (et non au démarrage) : elle n'est exigée que pour les routes qui l'utilisent.
        services.AddDbContext<DirectorySystemDbContext>((_, options) =>
            options.UseNpgsql(
                configuration.GetConnectionString(SystemConnectionStringName),
                npgsqlOptions => npgsqlOptions.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(30), errorCodesToAdd: null)));

        services.AddScoped<IUnitOfWork, DirectoryUnitOfWork>();
        services.AddScoped<IHasOutbox>(sp => sp.GetRequiredService<DirectoryDbContext>());
        services.AddScoped<IProcessedMessageStoreDbContext>(sp => sp.GetRequiredService<DirectoryDbContext>());
        services.AddScoped<IOutboxWriter, EfCoreOutboxWriter>();
        services.AddScoped<IOutboxStore>(sp => new EfCoreOutboxStore(sp.GetRequiredService<DirectoryDbContext>()));
        services.AddScoped<IEstablishmentRepository, EstablishmentRepository>();
        services.AddScoped<IProfessionalStateRepository, ProfessionalStateRepository>();
        services.AddScoped<IReferentialRepository, ReferentialRepository>();
        services.AddScoped<IPendingVerificationReader, PendingVerificationReader>();
        services.AddScoped<IAdminEstablishmentSearchReader, AdminEstablishmentSearchReader>();
        services.AddScoped<IPractitionerEstablishmentLookup, PractitionerEstablishmentLookup>();
        services.AddScoped<ISearchProjectionRepository, SearchProjectionRepository>();
        services.AddScoped<ISearchProjector, SearchProjector>();
        services.AddScoped<IDirectorySearchReader, DirectorySearchReader>();
        services.AddSingleton<IMessagePublisher, RabbitMQMessagePublisher>();
        services.AddApplicationRetryPipeline(configuration);
        services.AddOutboxProcessor(configuration);

        services.AddIntegrationEventConsumer(config => config
            .AddSubscription<MembershipChangedIntegrationEvent>("directory.staff.membership-changed", "staff.membership-changed")
            .AddSubscription<ProfessionalVerifiedIntegrationEvent>("directory.staff.professional-verified", "staff.professional-verified")
            .AddSubscription<ProfessionalSuspendedIntegrationEvent>("directory.staff.professional-suspended", "staff.professional-suspended")
            .AddSubscription<ProfessionalVerificationWithdrawnIntegrationEvent>("directory.staff.professional-verification-withdrawn", "staff.professional-verification-withdrawn")
            .AddSubscription<VerificationDocumentAddedIntegrationEvent>("directory.compliance.verification-document-added", "compliance.verification-document-added")
            .AddSubscription<ProfessionalProfileChangedIntegrationEvent>("directory.staff.professional-profile-changed", "staff.professional-profile-changed")
            .AddSubscription<ActChangedIntegrationEvent>("directory.staff.act-changed", "staff.act-changed")
            .AddSubscription<SlotsChangedIntegrationEvent>("directory.appointment.slots-changed", "appointment.slots-changed")
            .AddSubscription<CoverageCatalogImportedIntegrationEvent>("directory.compliance.coverage-catalog-imported", "compliance.coverage-catalog-imported"));

        return services;
    }
}
