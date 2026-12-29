using System.Reflection;
using FluentValidation;
using Healthy.Compliance.Application.IntegrationEvents;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.IntegrationEvents.Payment;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Healthy.Compliance.Application;

/// <summary>Configuration de l'injection de dépendances de la couche Application.</summary>
public static class DependencyInjection
{
    /// <summary>Ajoute les validateurs, les handlers CQRS et les handlers d'événements d'intégration.</summary>
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {

        services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());
        services.AddCqrsHandlers(Assembly.GetExecutingAssembly());
        services.TryAddSingleton(TimeProvider.System);

        services.AddScoped<IIntegrationEventHandler<StaffAdminActionRecordedIntegrationEvent>, StaffAdminActionRecordedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<DirectoryAdminActionRecordedIntegrationEvent>, DirectoryAdminActionRecordedIntegrationEventHandler>();

        services.AddScoped<IIntegrationEventHandler<PatientAdminActionRecordedIntegrationEvent>, PatientAdminActionRecordedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<PaymentAdminActionRecordedIntegrationEvent>, PaymentAdminActionRecordedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<Healthy.Shared.IntegrationEvents.Appointment.AppointmentAdminActionRecordedIntegrationEvent>, AppointmentAdminActionRecordedIntegrationEventHandler>();

        return services;
    }
}
