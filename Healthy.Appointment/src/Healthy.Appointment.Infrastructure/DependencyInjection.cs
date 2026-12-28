using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.Infrastructure.IntegrationEvents;
using Healthy.Appointment.Infrastructure.Persistence;
using Healthy.Appointment.Infrastructure.Persistence.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.DomainEvents;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Infrastructure.Guardianships;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.Infrastructure.Resilience;
using Healthy.Shared.IntegrationEvents.Compliance;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.IntegrationEvents.Payment;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Healthy.Appointment.Infrastructure;

/// <summary>
/// Configuration de l'injection de dépendances de la couche Infrastructure.
/// </summary>
public static class DependencyInjection
{
    /// <summary>Nom de la chaîne de connexion du rôle système <c>healthy_appointment_system</c> (D5), réservée au <see cref="AppointmentSystemDbContext"/>.</summary>
    public const string SystemConnectionStringName = "AppointmentSystem";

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
                }).AddInterceptors(sp.GetRequiredService<EstablishmentRlsConnectionInterceptor>(), sp.GetRequiredService<AppointmentSystemRlsInterceptor>()));

        // Portée système nommée (D12, V13) : singleton à état asynchrone, lue par l'intercepteur à chaque ouverture de connexion.
        services.AddSingleton<AppointmentSystemAccess>();
        services.AddSingleton<IAppointmentSystemAccess>(sp => sp.GetRequiredService<AppointmentSystemAccess>());
        services.AddScoped<AppointmentSystemRlsInterceptor>();

        // La chaîne du rôle système est lue à la création du contexte : elle n'est exigée que par les routes qui l'utilisent (D5).
        services.AddDbContext<AppointmentSystemDbContext>((_, options) =>
            options.UseNpgsql(
                configuration.GetConnectionString(SystemConnectionStringName),
                npgsqlOptions => npgsqlOptions.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(30), errorCodesToAdd: null)));
        services.Configure<AgendaOptions>(configuration.GetSection("Agenda"));
        services.Configure<BookingOptions>(configuration.GetSection(BookingOptions.SectionName));

        services.AddScoped<IUnitOfWork, AppointmentUnitOfWork>();
        services.AddScoped<IProcessedMessageStoreDbContext>(sp => sp.GetRequiredService<AppointmentDbContext>());
        services.AddScoped<IAgendaRepository, AgendaRepository>();
        services.AddScoped<IProfessionalWindowsReader, ProfessionalWindowsReader>();
        services.AddScoped<ISupportAppointmentsReader, SupportAppointmentsReader>();
        services.AddScoped<IProfessionalLock, ProfessionalLock>();
        services.AddScoped<INextAvailabilityGate, NextAvailabilityGate>();
        services.AddScoped<IHasOutbox>(sp => sp.GetRequiredService<AppointmentDbContext>());
        services.AddScoped<IOutboxWriter, EfCoreOutboxWriter>();
        services.AddScoped<IOutboxStore>(sp => new EfCoreOutboxStore(sp.GetRequiredService<AppointmentDbContext>()));
        services.AddScoped<IAppointmentRepository, AppointmentRepository>();
        services.AddScoped<IListingRepository, ListingRepository>();
        services.AddScoped<IWaitlistRepository, WaitlistRepository>();
        services.AddScoped<IGuardianshipDirectory, GuardianshipDirectory>();
        services.AddScoped<IPatientLock, PatientLock>();
        services.AddScoped<IWaitlistOfferGate, WaitlistOfferGate>();
        services.AddScoped<IPaymentHoldGate, PaymentHoldGate>();
        services.AddGuardianshipProjection<AppointmentDbContext>();
        // Après la projection générique : ces deux gestionnaires la remplacent et alimentent aussi le profil de la personne à charge (US-003 c1).
        services.AddScoped<IIntegrationEventHandler<DependentAddedIntegrationEvent>, BookingDependentAddedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<DependentUpdatedIntegrationEvent>, BookingDependentUpdatedIntegrationEventHandler>();
        services.AddScoped<IBookingEligibilityRepository, BookingEligibilityRepository>();
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.AddSingleton<IMessagePublisher, RabbitMQMessagePublisher>();
        services.AddApplicationRetryPipeline(configuration);
        services.AddOutboxProcessor(configuration);

        services.AddIntegrationEventConsumer(config => config
            .AddSubscription<ActChangedIntegrationEvent>("appointment.staff.act-changed", "staff.act-changed")
            .AddSubscription<MembershipChangedIntegrationEvent>("appointment.staff.membership-changed", "staff.membership-changed")
            .AddSubscription<ProfessionalSuspendedIntegrationEvent>("appointment.staff.professional-suspended", "staff.professional-suspended")
            .AddSubscription<ProfessionalProfileChangedIntegrationEvent>("appointment.staff.professional-profile-changed", "staff.professional-profile-changed")
            .AddSubscription<EstablishmentSettingsChangedIntegrationEvent>("appointment.directory.establishment-settings-changed", "directory.establishment-settings-changed")
            .AddSubscription<SiteChangedIntegrationEvent>("appointment.directory.site-changed", "directory.site-changed")
            .AddSubscription<DirectoryListingChangedIntegrationEvent>("appointment.directory.listing-changed", "directory.listing-changed")
            .AddSubscription<EstablishmentSuspendedIntegrationEvent>("appointment.directory.establishment-suspended", "directory.establishment-suspended")
            .AddSubscription<PatientAccountDeletedIntegrationEvent>("appointment.patient.account-deleted", "patient.account-deleted")
            .AddSubscription<ConsentGrantedIntegrationEvent>("appointment.compliance.consent-granted", "compliance.consent-granted")
            .AddSubscription<ConsentRevokedIntegrationEvent>("appointment.compliance.consent-revoked", "compliance.consent-revoked")
            .AddSubscription<PatientRegisteredIntegrationEvent>("appointment.patient.registered", "patient.registered")
            .AddSubscription<PatientProfileUpdatedIntegrationEvent>("appointment.patient.profile-updated", "patient.profile-updated")
            .AddSubscription<PaymentSucceededIntegrationEvent>("appointment.payment.succeeded", "payment.succeeded")
            .AddSubscription<PaymentFailedIntegrationEvent>("appointment.payment.failed", "payment.failed")
            .AddGuardianshipSubscriptions("appointment"));

        // Recalcul horaire des prochaines disponibilités (D8) : désactivable par Agenda:NextAvailability:Enabled=false (tests, instance de maintenance).
        services.TryAddSingleton(TimeProvider.System);
        if (configuration.GetValue("Agenda:NextAvailability:Enabled", true))
        {
            services.AddSingleton<NextAvailabilityHostedService>();
            services.AddHostedService(sp => sp.GetRequiredService<NextAvailabilityHostedService>());
        }

        // Offres de liste d'attente (D12) : désactivable par Agenda:WaitlistOffers:Enabled=false (tests, instance de maintenance).
        if (configuration.GetValue("Agenda:WaitlistOffers:Enabled", true))
            services.AddHostedService<WaitlistOfferHostedService>();

        // Expiration des retenues de paiement (D4) : désactivable par Booking:PaymentExpiry:Enabled=false (tests, instance de maintenance). Elle tourne même interrupteur désactivé.
        if (configuration.GetValue("Booking:PaymentExpiry:Enabled", true))
            services.AddHostedService<PaymentHoldExpiryHostedService>();

        return services;
    }
}
