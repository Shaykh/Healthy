using System.Reflection;
using FluentValidation;
using Healthy.Billing.Application.IntegrationEvents;
using Healthy.Shared.Application.Cqrs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Healthy.Billing.Application;

/// <summary>
/// Configuration de l'injection de dépendances de la couche Application.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Ajoute les services applicatifs (validateurs FluentValidation, handlers CQRS et options du brouillon de facture) à la collection de services.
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
