using Common = Healthy.Shared.Application.Common;
using SharedCqrs = Healthy.Shared.Application.Cqrs;
using MediatR;

namespace Healthy.Shared.Testing.Architecture;

/// <summary>
/// Interfaces CQRS ciblées par les règles 5.A.5 et 5.A.6 (décision D5). Les interfaces sont des paramètres : toute
/// nouvelle interface CQRS doit être ajoutée à <see cref="Default"/>, sans quoi les règles ne la voient pas.
/// Les interfaces génériques sont données sous leur forme ouverte (<c>typeof(IQuery&lt;&gt;)</c>).
/// </summary>
/// <param name="CommandInterfaces">Interfaces de commande.</param>
/// <param name="QueryInterfaces">Interfaces de requête.</param>
/// <param name="CommandHandlerInterfaces">Interfaces de gestionnaire de commande (le nom doit finir par <c>CommandHandler</c>).</param>
/// <param name="QueryHandlerInterfaces">Interfaces de gestionnaire de requête (le nom doit finir par <c>QueryHandler</c>).</param>
/// <param name="DomainEventHandlerInterfaces">
/// Interfaces de gestionnaire d'événement de domaine : un type qui en implémente une doit résider dans
/// <c>DomainEvents.Handlers</c> (règle 5.A.4). L'itération 05 y ajoute <c>IDomainEventHandler&lt;&gt;</c> à côté de <c>INotificationHandler&lt;&gt;</c>.
/// </param>
public sealed record CqrsConventions(
    IReadOnlyList<Type> CommandInterfaces,
    IReadOnlyList<Type> QueryInterfaces,
    IReadOnlyList<Type> CommandHandlerInterfaces,
    IReadOnlyList<Type> QueryHandlerInterfaces,
    IReadOnlyList<Type> DomainEventHandlerInterfaces)
{
    /// <summary>
    /// Interfaces de <c>Healthy.Shared.Application.Common</c> (liées à MediatR, retirées en fin d'itération 05) et de
    /// <c>Healthy.Shared.Application.Cqrs</c> (décorateurs), tant que les services migrent un par un.
    /// </summary>
    public static CqrsConventions Default { get; } = new(
        [typeof(Common.ICommand), typeof(Common.ICommand<>), typeof(SharedCqrs.ICommand), typeof(SharedCqrs.ICommand<>)],
        [typeof(Common.IQuery<>), typeof(SharedCqrs.IQuery<>)],
        [typeof(Common.ICommandHandler<>), typeof(Common.ICommandHandler<,>), typeof(SharedCqrs.ICommandHandler<>), typeof(SharedCqrs.ICommandHandler<,>)],
        [typeof(Common.IQueryHandler<,>), typeof(SharedCqrs.IQueryHandler<,>)],
        [typeof(INotificationHandler<>), typeof(SharedCqrs.IDomainEventHandler<>)]);

    /// <summary>Interfaces de commande et de requête.</summary>
    public IEnumerable<Type> RequestInterfaces => CommandInterfaces.Concat(QueryInterfaces);

    /// <summary>Interfaces de gestionnaire de commande et de requête.</summary>
    public IEnumerable<Type> HandlerInterfaces => CommandHandlerInterfaces.Concat(QueryHandlerInterfaces);

    /// <summary>Indique si <paramref name="type"/> implémente l'une des interfaces (formes ouvertes ou fermées).</summary>
    public static bool Implements(Type type, IEnumerable<Type> interfaces) =>
        interfaces.Any(candidate => type.GetInterfaces().Any(i =>
            i == candidate || (i.IsGenericType && i.GetGenericTypeDefinition() == candidate)));
}
