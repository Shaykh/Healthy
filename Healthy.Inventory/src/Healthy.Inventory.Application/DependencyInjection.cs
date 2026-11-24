using System.Reflection;
using FluentValidation;
using Healthy.Shared.Application.Cqrs;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Inventory.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());

        services.AddCqrsHandlers(Assembly.GetExecutingAssembly());

        return services;
    }
}
