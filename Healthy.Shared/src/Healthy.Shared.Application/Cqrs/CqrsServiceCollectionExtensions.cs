using System.Reflection;
using Healthy.Shared.Application.Cqrs.Decorators;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Shared.Application.Cqrs;

/// <summary>
/// Enregistrement des gestionnaires CQRS et de leur pipeline de décorateurs.
/// </summary>
public static class CqrsServiceCollectionExtensions
{
    /// <summary>
    /// Enregistre les gestionnaires de commandes, de requêtes et d'événements de domaine de <paramref name="assembly"/>,
    /// puis les décore.
    /// <list type="bullet">
    /// <item>Seules les interfaces à deux paramètres de type (<see cref="ICommandHandler{TCommand, TResult}"/>,
    /// <see cref="IQueryHandler{TQuery, TResult}"/>) et <see cref="IDomainEventHandler{TEvent}"/> sont enregistrées :
    /// <c>ICommandHandler&lt;TCommand&gt;</c> n'est pas résolvable, ce qui empêche de contourner le pipeline sans erreur (D9).</item>
    /// <item>Commandes : Logging (le plus externe), puis Validation, puis Retry, puis le gestionnaire.</item>
    /// <item>Requêtes : Logging, puis Validation, puis le gestionnaire (pas de Retry).</item>
    /// </list>
    /// Les validateurs FluentValidation, <c>IApplicationRetryPipeline</c> et <c>ICorrelationIdProvider</c> restent à enregistrer par l'appelant.
    /// </summary>
    /// <param name="services">Collection de services.</param>
    /// <param name="assembly">Assembly à analyser (couche Application d'un service).</param>
    /// <returns>La collection de services.</returns>
    /// <exception cref="InvalidOperationException">
    /// Si la méthode est appelée une seconde fois sur la même collection (D12) : les gestionnaires seraient décorés deux fois ;
    /// ou si <paramref name="assembly"/> ne contient aucun gestionnaire de commande, de requête ni d'événement de domaine
    /// (assembly passé par erreur). Un assembly sans requête, ou sans commande, reste accepté.
    /// </exception>
    public static IServiceCollection AddCqrsHandlers(this IServiceCollection services, Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(assembly);

        if (services.Any(d => d.ServiceType == typeof(CqrsHandlersMarker)))
        {
            throw new InvalidOperationException(
                "AddCqrsHandlers has already been called on this service collection; calling it again would decorate the handlers twice.");
        }

        var handlersBefore = services.Count(d => IsCqrsHandlerInterface(d.ServiceType));

        services.Scan(scan => scan.FromAssemblies(assembly)
            .AddClasses(
                classes => classes.AssignableToAny(typeof(ICommandHandler<,>), typeof(IQueryHandler<,>), typeof(IDomainEventHandler<>)),
                publicOnly: false)
            .As(type => type.GetInterfaces().Where(IsCqrsHandlerInterface))
            .WithScopedLifetime());

        if (services.Count(d => IsCqrsHandlerInterface(d.ServiceType)) == handlersBefore)
        {
            throw new InvalidOperationException(
                $"No command, query or domain event handler found in assembly {assembly.GetName().Name}; check the assembly passed to AddCqrsHandlers.");
        }

        services.AddSingleton<CqrsHandlersMarker>();

        // Le dernier décorateur enregistré est le plus externe : Retry, puis Validation, puis Logging.
        services.TryDecorate(typeof(ICommandHandler<,>), typeof(RetryCommandHandlerDecorator<,>));
        services.TryDecorate(typeof(ICommandHandler<,>), typeof(ValidationCommandHandlerDecorator<,>));
        services.TryDecorate(typeof(ICommandHandler<,>), typeof(LoggingCommandHandlerDecorator<,>));

        services.TryDecorate(typeof(IQueryHandler<,>), typeof(ValidationQueryHandlerDecorator<,>));
        services.TryDecorate(typeof(IQueryHandler<,>), typeof(LoggingQueryHandlerDecorator<,>));

        return services;
    }

    private static bool IsCqrsHandlerInterface(Type type) =>
        type.IsGenericType
        && (type.GetGenericTypeDefinition() == typeof(ICommandHandler<,>)
            || type.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)
            || type.GetGenericTypeDefinition() == typeof(IDomainEventHandler<>));

    /// <summary>Témoin d'un appel de <see cref="AddCqrsHandlers"/> sur la collection (D12).</summary>
    private sealed class CqrsHandlersMarker;
}
