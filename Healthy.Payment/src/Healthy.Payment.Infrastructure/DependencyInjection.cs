using Healthy.Payment.Application;
using Healthy.Payment.Application.Ports;
using Healthy.Payment.Domain.Repositories;
using Healthy.Payment.Infrastructure.Persistence;
using Healthy.Payment.Infrastructure.Persistence.Repositories;
using Healthy.Payment.Infrastructure.Provider;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Infrastructure.CorrelationId;
using Healthy.Shared.Infrastructure.DomainEvents;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Infrastructure.Guardianships;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.Infrastructure.Resilience;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Metrics;

namespace Healthy.Payment.Infrastructure;

/// <summary>Services d'infrastructure de Payment.</summary>
public static class DependencyInjection
{
    /// <summary>Chaîne de connexion du rôle <c>healthy_payment_system</c> (vues de supervision), réservée au <see cref="PaymentSystemDbContext"/>.</summary>
    public const string SystemConnectionStringName = "PaymentSystem";

    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var secret = PaymentConfigurationGuard.Validate(configuration, environment.IsProduction());

        services.AddEstablishmentContextInfrastructure();
        services.AddCorrelationId();
        services.AddDbContext<PaymentDbContext>((sp, options) =>
            options.UseNpgsql(
                configuration.GetConnectionString("DefaultConnection"),
                npgsql =>
                {
                    npgsql.MigrationsAssembly(typeof(PaymentDbContext).Assembly.FullName);
                    npgsql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(30), errorCodesToAdd: null);
                }).AddInterceptors(sp.GetRequiredService<EstablishmentRlsConnectionInterceptor>(), sp.GetRequiredService<PaymentSystemRlsInterceptor>()));

        services.AddSingleton<PaymentSystemAccess>();
        services.AddSingleton<IPaymentSystemAccess>(sp => sp.GetRequiredService<PaymentSystemAccess>());
        services.AddScoped<PaymentSystemRlsInterceptor>();
        services.AddDbContext<PaymentSystemDbContext>((_, options) =>
            options.UseNpgsql(
                configuration.GetConnectionString(SystemConnectionStringName),
                npgsql => npgsql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(30), errorCodesToAdd: null)));

        services.Configure<PaymentOptions>(configuration.GetSection("Payment"));
        services.AddScoped<IUnitOfWork, PaymentUnitOfWork>();
        services.AddScoped<IPaymentTransactionRunner, PaymentTransactionRunner>();
        services.AddScoped<IProcessedMessageStoreDbContext>(sp => sp.GetRequiredService<PaymentDbContext>());
        services.AddScoped<IHasOutbox>(sp => sp.GetRequiredService<PaymentDbContext>());
        services.AddScoped<IOutboxWriter, EfCoreOutboxWriter>();
        services.AddScoped<IOutboxStore>(sp => new EfCoreOutboxStore(sp.GetRequiredService<PaymentDbContext>()));
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<IRefundRepository, RefundRepository>();
        services.AddScoped<IPayableAppointmentRepository, PayableAppointmentRepository>();
        services.AddScoped<IGuardianshipDirectory, GuardianshipDirectory>();
        services.AddScoped<ISupervisionReader, SupervisionReader>();
        services.AddGuardianshipProjection<PaymentDbContext>();
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.AddSingleton<IMessagePublisher, RabbitMQMessagePublisher>();
        services.AddApplicationRetryPipeline(configuration);
        services.AddOutboxProcessor(configuration);

        services.TryAddSingleton(TimeProvider.System);
        var simulator = configuration.GetSection("Payment:Simulator").Get<SimulatorOptions>() ?? new SimulatorOptions();
        services.AddHttpClient(SimulatorNotifier.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(10));
        services.AddSingleton<ISimulatorNotifier>(sp => new SimulatorNotifier(
            sp.GetRequiredService<IHttpClientFactory>(), simulator, secret, sp.GetRequiredService<TimeProvider>(), sp.GetRequiredService<ILogger<SimulatorNotifier>>()));
        services.AddSingleton<IPaymentProvider>(sp => new SimulatorPaymentProvider(
            simulator, sp.GetRequiredService<ISimulatorNotifier>(), secret, sp.GetRequiredService<TimeProvider>()));

        services.AddIntegrationEventConsumer(config => config
            .AddSubscription<AppointmentPaymentRequestedIntegrationEvent>("payment.appointment.payment-requested", "appointment.payment-requested")
            .AddSubscription<AppointmentBookedIntegrationEvent>("payment.appointment.booked", "appointment.booked")
            .AddSubscription<AppointmentCancelledV2IntegrationEvent>("payment.appointment.cancelled.v2", "appointment.cancelled.v2")
            .AddSubscription<AppointmentPaymentUnappliedIntegrationEvent>("payment.appointment.payment-unapplied", "appointment.payment-unapplied")
            .AddSubscription<PatientAccountDeletedIntegrationEvent>("payment.patient.account-deleted", "patient.account-deleted")
            .AddGuardianshipSubscriptions("payment"));

        if (configuration.GetValue("Payment:Maintenance:Enabled", true))
        {
            var interval = TimeSpan.FromSeconds(Math.Max(1, configuration.GetValue("Payment:Maintenance:IntervalSeconds", 15)));
            services.AddHostedService(sp => new PaymentMaintenanceHostedService(
                sp.GetRequiredService<IServiceScopeFactory>(), interval, sp.GetRequiredService<TimeProvider>(),
                sp.GetRequiredService<ILogger<PaymentMaintenanceHostedService>>()));
        }

        services.ConfigureOpenTelemetryMeterProvider(builder => builder.AddMeter(PaymentMetrics.MeterName));

        return services;
    }
}
