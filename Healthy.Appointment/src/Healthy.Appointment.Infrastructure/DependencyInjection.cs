using Healthy.Appointment.Application.Common;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Appointment.Infrastructure.DomainEvents;
using Healthy.Appointment.Infrastructure.Messaging;
using Healthy.Appointment.Infrastructure.Persistence;
using Healthy.Appointment.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Appointment.Infrastructure;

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
        // Register DbContext
        services.AddDbContext<AppointmentDbContext>(options =>
            options.UseNpgsql(
                configuration.GetConnectionString("DefaultConnection"),
                npgsqlOptions =>
                {
                    npgsqlOptions.MigrationsAssembly(typeof(AppointmentDbContext).Assembly.FullName);
                    npgsqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(30),
                        errorCodesToAdd: null);
                }));

        // Register repositories
        services.AddScoped<IAppointmentRepository, AppointmentRepository>();

        // Register domain event dispatcher
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();

        // Register RabbitMQ message publisher
        services.AddSingleton<IMessagePublisher, RabbitMQMessagePublisher>();

        return services;
    }
}
