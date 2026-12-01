using System.Reflection;
using FluentValidation;
using Healthy.Shared.Application.Cqrs;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Appointment.Application;

/// <summary>
/// Configuration de l'injection de dépendances de la couche Application.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Ajoute les services applicatifs (validateurs FluentValidation et handlers CQRS) à la collection de services.
    /// </summary>
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());

        services.AddCqrsHandlers(Assembly.GetExecutingAssembly());

        return services;
    }
}
