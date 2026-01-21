using System.Reflection;
using FluentValidation;
using Healthy.Appointment.Application.Common;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Appointment.Application;

/// <summary>
/// Dependency injection configuration for the Application layer.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Adds application services to the service collection.
    /// </summary>
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        // Register FluentValidation validators
        services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());

        // Register MediatR with pipeline behaviors
        // Order matters: LoggingBehavior runs first, then ValidationBehavior
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(Assembly.GetExecutingAssembly());
            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        });

        // Note: IDomainEventDispatcher implementation should be registered in the Infrastructure layer
        // as it requires infrastructure dependencies (e.g., IServiceProvider, IMediator)

        return services;
    }
}
