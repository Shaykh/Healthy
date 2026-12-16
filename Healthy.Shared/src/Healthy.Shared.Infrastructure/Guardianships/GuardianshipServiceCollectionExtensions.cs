using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Healthy.Shared.Infrastructure.Guardianships;

/// <summary>Enregistrement de la projection générique <c>guardianships</c> (D5) dans un service consommateur.</summary>
public static class GuardianshipServiceCollectionExtensions
{
    /// <summary>
    /// Enregistre la projection, ses quatre consommateurs et <see cref="EfGuardianshipReader{TContext}"/> à la place de <c>NoGuardianshipReader</c>
    /// (implémentation par défaut). À appeler avec <see cref="AddGuardianshipSubscriptions"/> dans la configuration du consommateur d'événements.
    /// </summary>
    /// <typeparam name="TContext">Contexte EF Core du service, qui implémente <see cref="IGuardianshipsDbContext"/>.</typeparam>
    /// <param name="services">Collection de services.</param>
    public static IServiceCollection AddGuardianshipProjection<TContext>(this IServiceCollection services) where TContext : DbContext, IGuardianshipsDbContext
    {
        services.AddScoped<GuardianshipProjection<TContext>>();
        services.AddScoped<IIntegrationEventHandler<DependentAddedIntegrationEvent>, DependentAddedGuardianshipHandler<TContext>>();
        services.AddScoped<IIntegrationEventHandler<DependentGuardianAddedIntegrationEvent>, DependentGuardianAddedGuardianshipHandler<TContext>>();
        services.AddScoped<IIntegrationEventHandler<DependentUpdatedIntegrationEvent>, DependentUpdatedGuardianshipHandler<TContext>>();
        services.AddScoped<IIntegrationEventHandler<DependentRemovedIntegrationEvent>, DependentRemovedGuardianshipHandler<TContext>>();
        services.RemoveAll<IGuardianshipReader>();
        services.AddScoped<IGuardianshipReader, EfGuardianshipReader<TContext>>();
        return services;
    }

    /// <summary>Abonne le service aux quatre événements <c>patient.dependent-*</c> ; une file par événement, nommée <c>&lt;queuePrefix&gt;.&lt;routing key&gt;</c>.</summary>
    /// <param name="builder">Builder du consommateur.</param>
    /// <param name="queuePrefix">Préfixe de file, le nom du service (par exemple <c>compliance</c>).</param>
    public static IntegrationEventConsumerBuilder AddGuardianshipSubscriptions(this IntegrationEventConsumerBuilder builder, string queuePrefix) => builder
        .AddSubscription<DependentAddedIntegrationEvent>($"{queuePrefix}.patient.dependent-added", "patient.dependent-added")
        .AddSubscription<DependentGuardianAddedIntegrationEvent>($"{queuePrefix}.patient.dependent-guardian-added", "patient.dependent-guardian-added")
        .AddSubscription<DependentUpdatedIntegrationEvent>($"{queuePrefix}.patient.dependent-updated", "patient.dependent-updated")
        .AddSubscription<DependentRemovedIntegrationEvent>($"{queuePrefix}.patient.dependent-removed", "patient.dependent-removed");
}
