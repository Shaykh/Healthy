using System.Reflection;
using FluentValidation;
using Healthy.Directory.Application.IntegrationEvents;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Compliance;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Healthy.Directory.Application;

/// <summary>Configuration de l'injection de dépendances de la couche Application.</summary>
public static class DependencyInjection
{
    /// <summary>Ajoute les validateurs, les handlers CQRS et les handlers d'événements d'intégration consommés par Directory.</summary>
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());

        services.AddCqrsHandlers(Assembly.GetExecutingAssembly());
        services.TryAddSingleton(TimeProvider.System);

        services.AddScoped<IIntegrationEventHandler<MembershipChangedIntegrationEvent>, MembershipChangedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<ProfessionalVerifiedIntegrationEvent>, ProfessionalVerifiedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<ProfessionalSuspendedIntegrationEvent>, ProfessionalSuspendedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<ProfessionalVerificationWithdrawnIntegrationEvent>, ProfessionalVerificationWithdrawnIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<VerificationDocumentAddedIntegrationEvent>, VerificationDocumentAddedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<ProfessionalProfileChangedIntegrationEvent>, ProfessionalProfileChangedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<ActChangedIntegrationEvent>, ActChangedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<SlotsChangedIntegrationEvent>, SlotsChangedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<CoverageCatalogImportedIntegrationEvent>, CoverageCatalogImportedIntegrationEventHandler>();

        return services;
    }
}
