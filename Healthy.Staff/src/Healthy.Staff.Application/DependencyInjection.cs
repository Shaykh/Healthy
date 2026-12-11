using System.Reflection;
using FluentValidation;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.IntegrationEvents.Compliance;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Staff.Application.IntegrationEvents;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Healthy.Staff.Application;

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

        services.TryAddSingleton(TimeProvider.System);

        services.AddScoped<IIntegrationEventHandler<EstablishmentCreatedIntegrationEvent>, EstablishmentCreatedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<ReferentialChangedIntegrationEvent>, ReferentialChangedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<VerificationDocumentAddedIntegrationEvent>, VerificationDocumentAddedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<ProfessionalVerifiedIntegrationEvent>, ProfessionalVerifiedIntegrationEventHandler>();
        services.AddScoped<Identity.ProfessionalIdentitySynchronizer>();
        services.AddScoped<IIntegrationEventHandler<MembershipChangedIntegrationEvent>, MembershipChangedIdentitySyncHandler>();
        services.AddScoped<IIntegrationEventHandler<ProfessionalRegisteredIntegrationEvent>, ProfessionalRegisteredIdentitySyncHandler>();

        return services;
    }
}
