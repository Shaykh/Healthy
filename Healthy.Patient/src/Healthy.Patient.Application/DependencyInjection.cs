using System.Reflection;
using FluentValidation;
using Healthy.Patient.Application.Accounts;
using Healthy.Patient.Application.Deletion;
using Healthy.Patient.Application.IntegrationEvents;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Healthy.Patient.Application;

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
        services.AddScoped<CurrentPatientResolver>();
        services.AddScoped<DependentAccess>();
        services.AddScoped<AccountDeletionProcessor>();

        // Synchronisation Keycloak (D6, D9, D10) : Patient consomme ses propres événements.
        services.AddScoped<IIntegrationEventHandler<PatientRegisteredIntegrationEvent>, PatientRegisteredIdentitySyncHandler>();
        services.AddScoped<IIntegrationEventHandler<PatientPhoneChangedIntegrationEvent>, PatientPhoneChangedIdentitySyncHandler>();
        services.AddScoped<IIntegrationEventHandler<PatientDeletionRequestedIntegrationEvent>, PatientDeletionRequestedIdentitySyncHandler>();
        services.AddScoped<IIntegrationEventHandler<PatientAccountDeletedIntegrationEvent>, PatientAccountDeletedIdentitySyncHandler>();

        // Projection des fiches de l'annuaire pour les favoris (D8, RG-028).
        services.AddScoped<IIntegrationEventHandler<DirectoryListingChangedIntegrationEvent>, DirectoryListingChangedIntegrationEventHandler>();

        return services;
    }
}
