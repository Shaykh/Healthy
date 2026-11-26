using System.Reflection;
using FluentValidation;
using Healthy.Billing.Application.IntegrationEvents;
using Healthy.Shared.Application.Cqrs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Healthy.Billing.Application;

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

        services.AddSingleton<IValidateOptions<DraftInvoiceOptions>, DraftInvoiceOptionsValidator>();
        services.AddOptions<DraftInvoiceOptions>()
            .BindConfiguration(DraftInvoiceOptions.SectionName)
            .ValidateOnStart();

        return services;
    }
}
