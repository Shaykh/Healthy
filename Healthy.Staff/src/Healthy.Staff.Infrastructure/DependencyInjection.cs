using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.DomainEvents;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.Infrastructure.Resilience;
using Healthy.Shared.IntegrationEvents.Compliance;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Staff.Application.Abstractions;
using Healthy.Staff.Domain.Repositories;
using Healthy.Staff.Infrastructure.Identity;
using Healthy.Staff.Infrastructure.Invitations;
using Healthy.Staff.Infrastructure.Persistence;
using Healthy.Staff.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Healthy.Staff.Infrastructure;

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
        IConfiguration configuration,
        IHostEnvironment? environment = null)
    {
        services.AddEstablishmentContextInfrastructure();
        // L'outbox complète CorrelationId de l'enveloppe des événements (D7) : l'accesseur doit être résoluble hors du pipeline de l'API (tests, consommateurs).
        services.AddCorrelationId();
        services.AddDbContext<StaffDbContext>((sp, options) =>
            options.UseNpgsql(
                configuration.GetConnectionString("DefaultConnection"),
                npgsqlOptions =>
                {
                    npgsqlOptions.MigrationsAssembly(typeof(StaffDbContext).Assembly.FullName);
                    npgsqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(30),
                        errorCodesToAdd: null);
                }).AddInterceptors(sp.GetRequiredService<EstablishmentRlsConnectionInterceptor>()));

        services.AddScoped<IUnitOfWork, StaffUnitOfWork>();
        services.AddScoped<IHasOutbox>(sp => sp.GetRequiredService<StaffDbContext>());
        services.AddScoped<IOutboxWriter, EfCoreOutboxWriter>();
        services.AddScoped<IOutboxStore>(sp => new EfCoreOutboxStore(sp.GetRequiredService<StaffDbContext>()));
        services.AddScoped<IStaffRepository, StaffRepository>();
        services.AddScoped<IProcessedMessageStoreDbContext>(sp => sp.GetRequiredService<StaffDbContext>());
        services.AddScoped<IProfessionalRepository, ProfessionalRepository>();
        services.AddScoped<IMembershipRepository, MembershipRepository>();
        services.AddScoped<IActRepository, ActRepository>();
        services.AddSingleton<IInvitationLinkBuilder, InvitationLinkBuilder>();
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.AddSingleton<IMessagePublisher, RabbitMQMessagePublisher>();
        services.AddApplicationRetryPipeline(configuration);
        services.AddOutboxProcessor(configuration);

        // Consommateurs de Staff : création d'établissement (RG-016), référentiels (D15), justificatifs (RG-010) et octroi de practitioner à la vérification (RG-011).
        services.AddIntegrationEventConsumer(config => config
            .AddSubscription<EstablishmentCreatedIntegrationEvent>("staff.directory.establishment-created", "directory.establishment-created")
            .AddSubscription<ReferentialChangedIntegrationEvent>("staff.directory.referential-changed", "directory.referential-changed")
            .AddSubscription<VerificationDocumentAddedIntegrationEvent>("staff.compliance.verification-document-added", "compliance.verification-document-added")
            .AddSubscription<ProfessionalVerifiedIntegrationEvent>("staff.practitioner-grant", "staff.professional-verified")
            // Synchronisation des claims Keycloak (D7) : l'hôte consommateur lie une seule routing key par file, d'où deux files staff.identity-sync.*.
            .AddSubscription<ProfessionalRegisteredIntegrationEvent>("staff.identity-sync.professional-registered", "staff.professional-registered")
            .AddSubscription<MembershipChangedIntegrationEvent>("staff.identity-sync.membership-changed", "staff.membership-changed"));

        AddProfessionalIdentityAdmin(services, configuration, environment);

        return services;
    }

    /// <summary>
    /// Enregistre l'administration de l'identité Keycloak (<c>Keycloak:Admin:Provider</c> : <c>Http</c> par défaut, ou <c>Simulator</c>, refusé en Production). Le secret du client
    /// n'est lu qu'à l'authentification : une configuration incomplète fait échouer la synchronisation (reprise puis file morte), pas le démarrage du service.
    /// </summary>
    private static void AddProfessionalIdentityAdmin(IServiceCollection services, IConfiguration configuration, IHostEnvironment? environment)
    {
        var section = configuration.GetSection(KeycloakAdminOptions.SectionName);
        services.Configure<KeycloakAdminOptions>(section);
        services.TryAddSingleton(TimeProvider.System);

        var provider = section["Provider"] ?? "Http";
        if (string.Equals(provider, "Simulator", StringComparison.OrdinalIgnoreCase))
        {
            if (environment?.IsProduction() == true)
                throw new InvalidOperationException("Keycloak:Admin:Provider 'Simulator' is not allowed in the Production environment.");

            services.AddSingleton<SimulatorProfessionalIdentityAdmin>();
            services.AddSingleton<IProfessionalIdentityAdmin>(sp => sp.GetRequiredService<SimulatorProfessionalIdentityAdmin>());
        }
        else if (string.Equals(provider, "Http", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IProfessionalIdentityAdmin>(sp => new KeycloakProfessionalIdentityAdmin(
                new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(2) }) { Timeout = TimeSpan.FromSeconds(30) },
                sp.GetRequiredService<IOptions<KeycloakAdminOptions>>(),
                sp.GetRequiredService<TimeProvider>(),
                sp.GetRequiredService<ILogger<KeycloakProfessionalIdentityAdmin>>()));
        }
        else
        {
            throw new InvalidOperationException($"Unknown Keycloak:Admin:Provider '{provider}': expected 'Http' or 'Simulator'.");
        }
    }
}
