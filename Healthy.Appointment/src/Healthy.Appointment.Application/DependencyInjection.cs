using System.Reflection;
using FluentValidation;
using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Application.IntegrationEvents;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.IntegrationEvents.Compliance;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.IntegrationEvents.Payment;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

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
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IAgendaAccess, AgendaAccess>();
        services.AddScoped<INextAvailabilityRecalculator, NextAvailabilityRecalculator>();
        services.AddScoped<NextAvailabilityRefresher>();

        // Réservation et liste d'attente (itération 16)
        services.AddScoped<IBookingPlanner, BookingPlanner>();
        services.AddScoped<IBookingEligibility, BookingEligibility>();
        services.AddScoped<BookingConsentProjection>();
        services.AddScoped<BookingProfileProjection>();
        services.AddScoped<IIntegrationEventHandler<ConsentGrantedIntegrationEvent>, BookingConsentGrantedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<ConsentRevokedIntegrationEvent>, BookingConsentRevokedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<PatientRegisteredIntegrationEvent>, BookingPatientRegisteredIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<PatientProfileUpdatedIntegrationEvent>, BookingPatientProfileUpdatedIntegrationEventHandler>();
        services.AddScoped<IWaitlistOfferService, WaitlistOfferService>();
        services.AddScoped<IUpcomingAppointmentsCanceller, UpcomingAppointmentsCanceller>();
        services.AddScoped<WaitlistOfferExpiryService>();

        // Paiement en ligne (itération 17)
        services.AddScoped<PaymentHoldExpiryService>();
        services.AddScoped<IIntegrationEventHandler<PaymentSucceededIntegrationEvent>, PaymentSucceededIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<PaymentFailedIntegrationEvent>, PaymentFailedIntegrationEventHandler>();

        // Consommateurs de la projection de l'agenda (itération 15, D4) ; les abonnements RabbitMQ sont déclarés par l'Infrastructure.
        services.AddScoped<IIntegrationEventHandler<ActChangedIntegrationEvent>, ActChangedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<MembershipChangedIntegrationEvent>, MembershipChangedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<ProfessionalSuspendedIntegrationEvent>, ProfessionalSuspendedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<PatientAccountDeletedIntegrationEvent>, PatientAccountDeletedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<ProfessionalProfileChangedIntegrationEvent>, ProfessionalProfileChangedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<EstablishmentSettingsChangedIntegrationEvent>, EstablishmentSettingsChangedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<SiteChangedIntegrationEvent>, SiteChangedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<DirectoryListingChangedIntegrationEvent>, ListingChangedIntegrationEventHandler>();
        services.AddScoped<IIntegrationEventHandler<EstablishmentSuspendedIntegrationEvent>, EstablishmentSuspendedIntegrationEventHandler>();

        return services;
    }
}
