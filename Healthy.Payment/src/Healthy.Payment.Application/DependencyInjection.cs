using System.Reflection;
using FluentValidation;
using Healthy.Payment.Application.IntegrationEvents;
using Healthy.Payment.Application.Services;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Healthy.Payment.Application;

/// <summary>Services applicatifs de Payment.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());
        services.AddCqrsHandlers(Assembly.GetExecutingAssembly());
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<PaymentMetrics>();
        services.AddScoped<IPaymentSettlement, PaymentSettlement>();
        services.AddScoped<IPaymentReconciliation, PaymentReconciliation>();
        services.AddScoped<IRefundFollowUp, RefundFollowUp>();

        services.AddScoped<IIntegrationEventHandler<AppointmentBookedIntegrationEvent>, AppointmentBookedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<AppointmentPaymentRequestedIntegrationEvent>, AppointmentPaymentRequestedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<AppointmentCancelledV2IntegrationEvent>, AppointmentCancelledIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<AppointmentPaymentUnappliedIntegrationEvent>, AppointmentPaymentUnappliedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<PatientAccountDeletedIntegrationEvent>, PatientAccountDeletedIntegrationEventHandler>();

        return services;
    }
}
