using System.Reflection;
using FluentValidation;
using Healthy.Notification.Application.IntegrationEvents;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Billing;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Notification.Application;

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

        // Integration event handlers
        services.AddScoped<IIntegrationEventHandler<PatientCreatedIntegrationEvent>, PatientCreatedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<InvoiceCreatedIntegrationEvent>, InvoiceCreatedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<AppointmentCancelledIntegrationEvent>, AppointmentCancelledIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<AppointmentCompletedIntegrationEvent>, AppointmentCompletedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<AppointmentCreatedIntegrationEvent>, AppointmentCreatedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<AppointmentConfirmedIntegrationEvent>, AppointmentConfirmedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<AppointmentRescheduledIntegrationEvent>, AppointmentRescheduledIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<AppointmentNoShowIntegrationEvent>, AppointmentNoShowIntegrationEventHandler>();

        return services;
    }
}
