using System.Reflection;
using FluentValidation;
using Healthy.Notification.Application.Commands.MarkNotificationRead;
using Healthy.Notification.Application.Commands.UpdateMyNotificationPreferences;
using Healthy.Notification.Application.Queries.GetMyNotificationPreferences;
using Healthy.Notification.Application.Queries.ListMyNotifications;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Cqrs.Decorators;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Application.Logging;
using Healthy.Shared.Application.Resilience;
using Healthy.Shared.Domain.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Application.Tests;

public class DependencyInjectionTests
{
    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenReturnsServiceCollection()
    {
        var services = new ServiceCollection();
        var result = services.AddApplicationServices();
        result.ShouldBe(services);
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenRegistersAllValidators()
    {
        var services = new ServiceCollection();
        services.AddApplicationServices();

        var serviceProvider = services.BuildServiceProvider();
        serviceProvider.GetService<IValidator<MarkNotificationReadCommand>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<UpdateMyNotificationPreferencesCommand>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<ListMyNotificationsQuery>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<GetMyNotificationPreferencesQuery>>().ShouldNotBeNull();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenRegistersCqrsHandlers()
    {
        var services = new ServiceCollection();
        services.AddApplicationServices();

        services.Any(s => s.ServiceType.IsGenericType && s.ServiceType.GetGenericTypeDefinition() == typeof(ICommandHandler<,>))
            .ShouldBeTrue();
        services.Any(s => s.ServiceType.IsGenericType && s.ServiceType.GetGenericTypeDefinition() == typeof(IQueryHandler<,>))
            .ShouldBeTrue();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServicesTwice_ThenThrowsInvalidOperationException()
    {
        var services = new ServiceCollection();
        services.AddApplicationServices();

        Should.Throw<InvalidOperationException>(() => services.AddApplicationServices());
    }

    [Fact]
    public void GivenApplicationAssembly_WhenListingCommandsAndQueries_ThenBothKindsAreFound()
    {
        // Non-vacuité : les théories ci-dessous énumèrent ces types par réflexion.
        CommandTypes().ShouldNotBeEmpty();
        QueryTypes().ShouldNotBeEmpty();
    }

    [Fact]
    public void GivenApplicationAssembly_WhenListingDomainEventHandlers_ThenThereAreNone()
    {
        // Notification n'a aucun événement de domaine (pas de dispatcher) : le cas est documenté explicitement.
        DomainEventHandlerTypes().ShouldBeEmpty();
    }

    [Fact]
    public void GivenMarkReadCommand_WhenResolvingItsHandler_ThenItIsReachableOnlyThroughTheTwoParameterInterface()
    {
        // La commande est à arité 1 (ICommand) : seule la forme ICommandHandler<Cmd, Result> est résolvable (D9).
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetService<ICommandHandler<MarkNotificationReadCommand, Result>>().ShouldNotBeNull();
        scope.ServiceProvider.GetService<ICommandHandler<MarkNotificationReadCommand>>().ShouldBeNull();
    }

    [Theory]
    [MemberData(nameof(CommandNames))]
    public void GivenCommand_WhenResolvingItsHandler_ThenChainIsLoggingValidationRetryHandler(string commandName)
    {
        var commandType = CommandTypes().Single(t => t.Name == commandName);
        var resultType = ResultTypeOf(commandType, typeof(ICommand<>));
        var handlerInterface = typeof(ICommandHandler<,>).MakeGenericType(commandType, resultType);

        using var provider = BuildProvider();
        using var scope = provider.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService(handlerInterface);

        Chain(handler).ShouldBe(
        [
            typeof(LoggingCommandHandlerDecorator<,>),
            typeof(ValidationCommandHandlerDecorator<,>),
            typeof(RetryCommandHandlerDecorator<,>),
            ImplementationOf(handlerInterface),
        ]);
    }

    [Theory]
    [MemberData(nameof(QueryNames))]
    public void GivenQuery_WhenResolvingItsHandler_ThenChainIsLoggingValidationHandlerWithoutRetry(string queryName)
    {
        var queryType = QueryTypes().Single(t => t.Name == queryName);
        var resultType = ResultTypeOf(queryType, typeof(IQuery<>));
        var handlerInterface = typeof(IQueryHandler<,>).MakeGenericType(queryType, resultType);

        using var provider = BuildProvider();
        using var scope = provider.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService(handlerInterface);

        Chain(handler).ShouldBe(
        [
            typeof(LoggingQueryHandlerDecorator<,>),
            typeof(ValidationQueryHandlerDecorator<,>),
            ImplementationOf(handlerInterface),
        ]);
    }

    public static IEnumerable<object[]> CommandNames() => CommandTypes().Select(t => new object[] { t.Name });

    public static IEnumerable<object[]> QueryNames() => QueryTypes().Select(t => new object[] { t.Name });

    private static readonly Assembly ApplicationAssembly = typeof(Healthy.Notification.Application.DependencyInjection).Assembly;

    private static List<Type> CommandTypes() => TypesImplementing(typeof(ICommand<>));

    private static List<Type> QueryTypes() => TypesImplementing(typeof(IQuery<>));

    private static List<Type> TypesImplementing(Type openInterface) =>
        ApplicationAssembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false }
                && t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == openInterface))
            .ToList();

    private static List<Type> DomainEventHandlerTypes() =>
        ApplicationAssembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false }
                && t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IDomainEventHandler<>)))
            .ToList();

    private static Type ResultTypeOf(Type messageType, Type openInterface) =>
        messageType.GetInterfaces()
            .Single(i => i.IsGenericType && i.GetGenericTypeDefinition() == openInterface)
            .GetGenericArguments()[0];

    private static Type ImplementationOf(Type handlerInterface) =>
        ApplicationAssembly.GetTypes().Single(t => t is { IsClass: true, IsAbstract: false } && handlerInterface.IsAssignableFrom(t));

    /// <summary>
    /// Conteneur de l'Application Notification : les dépendances des handlers et des décorateurs (repository, corrélation, pipeline de retry) sont simulées, le reste est enregistré par AddApplicationServices.
    /// </summary>
    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddSingleton(Mock.Of<INotificationRepository>());
        services.AddSingleton(Mock.Of<ICorrelationIdProvider>());
        services.AddSingleton(Mock.Of<IApplicationRetryPipeline>());
        services.AddSingleton(Mock.Of<ICurrentUser>());
        services.AddSingleton(Mock.Of<IAppNotificationRepository>());
        services.AddSingleton(Mock.Of<INotificationPreferenceRepository>());
        services.AddSingleton(Mock.Of<IUnitOfWork>());
        services.AddApplicationServices();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    /// <summary>
    /// Parcourt la chaîne en suivant, à chaque niveau, le champ d'instance qui référence le handler décoré
    /// (paramètre <c>inner</c> capturé par le constructeur principal), du plus externe au handler.
    /// </summary>
    private static List<Type> Chain(object handler)
    {
        var chain = new List<Type>();
        object? current = handler;
        while (current is not null)
        {
            var type = current.GetType();
            chain.Add(type.IsGenericType ? type.GetGenericTypeDefinition() : type);
            var instance = current;
            current = type
                .GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                .Select(f => f.GetValue(instance))
                .FirstOrDefault(v => v is not null && IsHandler(v.GetType()));
        }

        return chain;
    }

    private static bool IsHandler(Type type) =>
        type.GetInterfaces().Any(i => i.IsGenericType
            && (i.GetGenericTypeDefinition() == typeof(ICommandHandler<,>)
                || i.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)));
}
