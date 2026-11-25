using System.Reflection;
using FluentValidation;
using Healthy.Shared.Application.Cqrs;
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
        services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());

        services.AddCqrsHandlers(Assembly.GetExecutingAssembly());

        return services;
    }
}
