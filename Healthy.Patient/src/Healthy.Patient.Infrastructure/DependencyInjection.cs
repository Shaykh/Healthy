using Healthy.Patient.Application.Abstractions;
using Healthy.Patient.Domain.Repositories;
using Healthy.Patient.Infrastructure.Identity;
using Healthy.Patient.Infrastructure.Persistence;
using Healthy.Patient.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.DomainEvents;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.Infrastructure.Resilience;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Healthy.Patient.Infrastructure;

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
        services.AddDbContext<PatientDbContext>((sp, options) =>
            options.UseNpgsql(
                configuration.GetConnectionString("DefaultConnection"),
                npgsqlOptions =>
                {
                    npgsqlOptions.MigrationsAssembly(typeof(PatientDbContext).Assembly.FullName);
                    npgsqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(30),
                        errorCodesToAdd: null);
                }).AddInterceptors(sp.GetRequiredService<EstablishmentRlsConnectionInterceptor>(), sp.GetRequiredService<PatientAccountRlsInterceptor>()));

        // RLS de Patients (correction du point d'arrêt 2) : sub du jeton et portée système nommée, posés à chaque ouverture de connexion.
        services.AddSingleton<PatientSystemAccess>();
        services.AddSingleton<IPatientSystemAccess>(sp => sp.GetRequiredService<PatientSystemAccess>());
        services.AddScoped<PatientAccountRlsInterceptor>();

        services.AddScoped<IUnitOfWork, PatientUnitOfWork>();
        services.AddScoped<IHasOutbox>(sp => sp.GetRequiredService<PatientDbContext>());
        services.AddScoped<IOutboxWriter, EfCoreOutboxWriter>();
        services.AddScoped<IOutboxStore>(sp => new EfCoreOutboxStore(sp.GetRequiredService<PatientDbContext>()));
        services.AddScoped<IPatientRepository, PatientRepository>();
        services.AddScoped<IPatientAccountRepository, PatientAccountRepository>();
        services.AddScoped<IFavoriteRepository, FavoriteRepository>();
        services.AddScoped<IProcessedMessageStoreDbContext>(sp => sp.GetRequiredService<PatientDbContext>());
        services.AddScoped<IDueAccountDeletions, DueAccountDeletions>();
        services.AddScoped<ISupportPatientAccountReader, SupportPatientAccountReader>();
        // D5 : Patient implémente le port des délégations sur sa table Dependencies (remplace l'implémentation par défaut de Shared).
        services.Replace(ServiceDescriptor.Scoped<IGuardianshipReader, PatientGuardianshipReader>());
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.AddSingleton<IMessagePublisher, RabbitMQMessagePublisher>();
        services.AddApplicationRetryPipeline(configuration);
        services.AddOutboxProcessor(configuration);

        // Synchronisation de l'identité Keycloak (D6, D9, D10) : Patient consomme ses propres événements, une file par routing key (l'hôte consommateur lie une seule clé par file).
        services.AddIntegrationEventConsumer(config => config
            .AddSubscription<PatientRegisteredIntegrationEvent>("patient.identity-sync.registered", "patient.registered")
            .AddSubscription<PatientPhoneChangedIntegrationEvent>("patient.identity-sync.phone-changed", "patient.phone-changed")
            .AddSubscription<PatientDeletionRequestedIntegrationEvent>("patient.identity-sync.deletion-requested", "patient.deletion-requested")
            .AddSubscription<PatientAccountDeletedIntegrationEvent>("patient.identity-sync.account-deleted", "patient.account-deleted")
            .AddSubscription<DirectoryListingChangedIntegrationEvent>("patient.directory.listing-changed", "directory.listing-changed"));

        AddPatientIdentityAdmin(services, configuration, environment);

        // Suppression des comptes échus (D10) : tâche horaire, désactivable par Patient:AccountDeletion:Enabled=false (tests, instance de maintenance).
        services.TryAddSingleton(TimeProvider.System);
        if (configuration.GetValue("Patient:AccountDeletion:Enabled", true))
        {
            services.AddSingleton<AccountDeletionHostedService>();
            services.AddHostedService(sp => sp.GetRequiredService<AccountDeletionHostedService>());
        }

        return services;
    }

    /// <summary>
    /// Enregistre l'administration de l'identité Keycloak (<c>Keycloak:Admin:Provider</c> : <c>Http</c> par défaut, ou <c>Simulator</c>, refusé en Production). Le secret du client
    /// n'est lu qu'à l'authentification : une configuration incomplète fait échouer la synchronisation (reprise puis file morte), pas le démarrage du service.
    /// </summary>
    private static void AddPatientIdentityAdmin(IServiceCollection services, IConfiguration configuration, IHostEnvironment? environment)
    {
        var section = configuration.GetSection(KeycloakAdminOptions.SectionName);
        services.Configure<KeycloakAdminOptions>(section);

        var provider = section["Provider"] ?? "Http";
        if (string.Equals(provider, "Simulator", StringComparison.OrdinalIgnoreCase))
        {
            if (environment?.IsProduction() == true)
                throw new InvalidOperationException("Keycloak:Admin:Provider 'Simulator' is not allowed in the Production environment.");

            services.AddSingleton<SimulatorPatientIdentityAdmin>();
            services.AddSingleton<IPatientIdentityAdmin>(sp => sp.GetRequiredService<SimulatorPatientIdentityAdmin>());
        }
        else if (string.Equals(provider, "Http", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IPatientIdentityAdmin>(sp => new KeycloakPatientIdentityAdmin(
                new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(2) }) { Timeout = TimeSpan.FromSeconds(30) },
                sp.GetRequiredService<IOptions<KeycloakAdminOptions>>(),
                sp.GetRequiredService<TimeProvider>(),
                sp.GetRequiredService<ILogger<KeycloakPatientIdentityAdmin>>()));
        }
        else
        {
            throw new InvalidOperationException($"Unknown Keycloak:Admin:Provider '{provider}': expected 'Http' or 'Simulator'.");
        }
    }
}
