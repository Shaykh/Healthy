using System.Reflection;
using FluentValidation;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Cqrs.Decorators;
using Healthy.Shared.Application.Logging;
using Healthy.Shared.Application.Resilience;
using Healthy.Shared.Application.Tests.Characterization;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Shouldly;

namespace Healthy.Shared.Application.Tests.Cqrs;

/// <summary>
/// Tests de <see cref="CqrsServiceCollectionExtensions.AddCqrsHandlers"/> : ordre de la chaîne de décorateurs,
/// formes résolvables (D9) et appel unique (D12). Les types de test viennent de <c>Characterization/</c>.
/// </summary>
public sealed class CqrsServiceCollectionExtensionsTests
{
    private static readonly Assembly TestAssembly = typeof(CqrsServiceCollectionExtensionsTests).Assembly;

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<HandlerProbe>();
        services.AddSingleton(Mock.Of<ICorrelationIdProvider>());
        services.AddSingleton(Mock.Of<IApplicationRetryPipeline>());
        services.AddSingleton<IValidator<CharacterizationCommand>, CharacterizationCommandValidator>();
        services.AddSingleton<IValidator<CharacterizationValueCommand>, CharacterizationValueCommandValidator>();

        services.AddCqrsHandlers(TestAssembly);
        return services.BuildServiceProvider();
    }

    /// <summary>
    /// Parcourt la chaîne en suivant, à chaque niveau, le champ d'instance qui référence le gestionnaire décoré
    /// (paramètre <c>inner</c> capturé par le constructeur principal). Renvoie les types de la chaîne, du plus externe au gestionnaire.
    /// </summary>
    private static List<Type> Chain(object handler)
    {
        var chain = new List<Type>();
        object? current = handler;
        while (current is not null)
        {
            var type = current.GetType();
            chain.Add(type.IsGenericType ? type.GetGenericTypeDefinition() : type);
            current = type
                .GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                .Select(f => f.GetValue(current))
                .FirstOrDefault(v => v is not null && IsHandler(v.GetType()));
        }

        return chain;
    }

    private static bool IsHandler(Type type) =>
        type.GetInterfaces().Any(i => i.IsGenericType
            && (i.GetGenericTypeDefinition() == typeof(ICommandHandler<,>)
                || i.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)));

    [Fact]
    public void Given_CommandHandlerWithTwoTypeArguments_When_Resolved_Then_ChainIsLoggingValidationRetryHandler()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<CharacterizationValueCommand, Result<string>>>();

        Chain(handler).ShouldBe(
        [
            typeof(LoggingCommandHandlerDecorator<,>),
            typeof(ValidationCommandHandlerDecorator<,>),
            typeof(RetryCommandHandlerDecorator<,>),
            typeof(CharacterizationValueCommandHandler),
        ]);
    }

    [Fact]
    public void Given_CommandHandlerDeclaredWithOneTypeArgument_When_ResolvedWithResult_Then_ChainIsLoggingValidationRetryHandler()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<CharacterizationCommand, Result>>();

        Chain(handler).ShouldBe(
        [
            typeof(LoggingCommandHandlerDecorator<,>),
            typeof(ValidationCommandHandlerDecorator<,>),
            typeof(RetryCommandHandlerDecorator<,>),
            typeof(CharacterizationCommandHandler),
        ]);
    }

    [Fact]
    public void Given_CommandHandlerDeclaredWithOneTypeArgument_When_ResolvedWithOneTypeArgument_Then_NothingIsResolved()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        // D9 : la forme à un paramètre n'est pas enregistrée, sinon elle contournerait le pipeline sans erreur.
        scope.ServiceProvider.GetService<ICommandHandler<CharacterizationCommand>>().ShouldBeNull();
        Should.Throw<InvalidOperationException>(
            () => scope.ServiceProvider.GetRequiredService<ICommandHandler<CharacterizationCommand>>());
    }

    [Fact]
    public void Given_QueryHandler_When_Resolved_Then_ChainIsLoggingValidationHandlerWithoutRetry()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        var handler = scope.ServiceProvider.GetRequiredService<IQueryHandler<CharacterizationQuery, Result<string>>>();

        Chain(handler).ShouldBe(
        [
            typeof(LoggingQueryHandlerDecorator<,>),
            typeof(ValidationQueryHandlerDecorator<,>),
            typeof(CharacterizationQueryHandler),
        ]);
    }

    [Fact]
    public void Given_DomainEventHandler_When_Resolved_Then_HandlerIsRegisteredAndNotDecorated()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        var handlers = scope.ServiceProvider.GetServices<IDomainEventHandler<CqrsTestDomainEvent>>().ToList();

        handlers.Count.ShouldBe(1);
        handlers[0].ShouldBeOfType<CqrsTestDomainEventHandler>();
    }

    [Fact]
    public void Given_AssemblyWithoutCqrsHandler_When_AddingCqrsHandlers_Then_ThrowsInvalidOperationException()
    {
        var services = new ServiceCollection();

        var exception = Should.Throw<InvalidOperationException>(
            () => services.AddCqrsHandlers(typeof(ServiceCollection).Assembly));

        exception.Message.ShouldContain("No command, query or domain event handler found");
        services.ShouldBeEmpty(); // aucun enregistrement partiel, pas même le témoin D12
    }

    [Fact]
    public void Given_AssemblyWithCommandsButNoQuery_When_AddingCqrsHandlers_Then_IsAcceptedAndCommandsAreDecorated()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Mock.Of<ICorrelationIdProvider>());
        services.AddSingleton(Mock.Of<IApplicationRetryPipeline>());
        services.AddCqrsHandlers(BuildCommandOnlyAssembly());

        services.Any(d => d.ServiceType.IsGenericType
            && d.ServiceType.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)).ShouldBeFalse();

        // REV-05-015 : la décoration est prouvée par la chaîne effectivement résolue, pas par la seule présence d'un descripteur.
        var commandHandlerType = services
            .Where(d => !d.IsKeyedService && d.ServiceType.IsGenericType
                && d.ServiceType.GetGenericTypeDefinition() == typeof(ICommandHandler<,>))
            .Select(d => d.ServiceType)
            .Single();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService(commandHandlerType);

        var chain = Chain(handler);
        chain.Take(3).ShouldBe(
        [
            typeof(LoggingCommandHandlerDecorator<,>),
            typeof(ValidationCommandHandlerDecorator<,>),
            typeof(RetryCommandHandlerDecorator<,>),
        ]);
        chain.Last().Name.ShouldBe("DynamicCommandHandler");
    }

    [Fact]
    public void Given_AddCqrsHandlers_When_Scanning_Then_HandlersAreRegisteredOnlyUnderCqrsInterfacesAsScoped()
    {
        var services = new ServiceCollection();
        services.AddCqrsHandlers(TestAssembly);

        // Le témoin D12 est le seul descripteur étranger aux gestionnaires.
        var handlerDescriptors = services.Where(d => d.ServiceType.Name != "CqrsHandlersMarker").ToList();

        handlerDescriptors.ShouldNotBeEmpty();
        handlerDescriptors.ShouldAllBe(d => d.Lifetime == ServiceLifetime.Scoped);
        handlerDescriptors.ShouldAllBe(d => d.ServiceType.IsGenericType
            && (d.ServiceType.GetGenericTypeDefinition() == typeof(ICommandHandler<,>)
                || d.ServiceType.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)
                || d.ServiceType.GetGenericTypeDefinition() == typeof(IDomainEventHandler<>)));

        var serviceTypes = handlerDescriptors.Select(d => d.ServiceType).ToList();
        serviceTypes.ShouldContain(typeof(ICommandHandler<CharacterizationCommand, Result>));
        serviceTypes.ShouldContain(typeof(ICommandHandler<CharacterizationValueCommand, Result<string>>));
        serviceTypes.ShouldContain(typeof(ICommandHandler<CharacterizationUnvalidatedCommand, Result<string>>));
        serviceTypes.ShouldContain(typeof(IQueryHandler<CharacterizationQuery, Result<string>>));
        serviceTypes.ShouldContain(typeof(IDomainEventHandler<CqrsTestDomainEvent>));

        // Ni le type concret, ni l'interface à un paramètre, ni les interfaces historiques ne sont enregistrés.
        serviceTypes.ShouldNotContain(typeof(CharacterizationCommandHandler));
        serviceTypes.ShouldNotContain(typeof(ICommandHandler<CharacterizationCommand>));
    }

    [Fact]
    public async Task Given_InvalidValueCommand_When_HandledThroughDecorators_Then_ValidationFailureIsReturnedAsTypedResult()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<CharacterizationValueCommand, Result<string>>>();

        var result = await handler.HandleAsync(new CharacterizationValueCommand(string.Empty), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldBe("Name is required");
        provider.GetRequiredService<HandlerProbe>().Calls.ShouldBe(0);
    }

    /// <summary>Assembly dynamique qui contient une commande et son gestionnaire, sans aucune requête.</summary>
    private static Assembly BuildCommandOnlyAssembly()
    {
        var module = System.Reflection.Emit.AssemblyBuilder
            .DefineDynamicAssembly(new AssemblyName("CommandOnlyAssembly"), System.Reflection.Emit.AssemblyBuilderAccess.Run)
            .DefineDynamicModule("CommandOnlyAssembly");

        var command = module.DefineType("DynamicCommand", TypeAttributes.Public | TypeAttributes.Sealed, typeof(object), [typeof(ICommand)]);
        var commandType = command.CreateType();

        var handlerInterface = typeof(ICommandHandler<>).MakeGenericType(commandType);
        var handler = module.DefineType("DynamicCommandHandler", TypeAttributes.Public | TypeAttributes.Sealed, typeof(object), [handlerInterface]);
        handler.DefineDefaultConstructor(MethodAttributes.Public);
        var method = handler.DefineMethod(
            "HandleAsync",
            MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.Final | MethodAttributes.HideBySig | MethodAttributes.NewSlot,
            typeof(Task<Result>),
            [commandType, typeof(CancellationToken)]);
        var il = method.GetILGenerator();
        il.Emit(System.Reflection.Emit.OpCodes.Ldnull);
        il.Emit(System.Reflection.Emit.OpCodes.Ret);
        handler.DefineMethodOverride(method, handlerInterface.GetMethod("HandleAsync")
            ?? typeof(ICommandHandler<,>).MakeGenericType(commandType, typeof(Result)).GetMethod("HandleAsync")!);
        handler.CreateType();

        return module.Assembly;
    }

    [Fact]
    public void Given_AddCqrsHandlersAlreadyCalled_When_CalledAgain_Then_ThrowsInvalidOperationException()
    {
        var services = new ServiceCollection();
        services.AddCqrsHandlers(TestAssembly);

        var exception = Should.Throw<InvalidOperationException>(() => services.AddCqrsHandlers(TestAssembly));

        exception.Message.ShouldContain("already been called");
    }
}

/// <summary>Événement de domaine de test.</summary>
public sealed record CqrsTestDomainEvent(DateTime OccurredOn) : IDomainEvent;

/// <summary>Gestionnaire de test de <see cref="CqrsTestDomainEvent"/>.</summary>
public sealed class CqrsTestDomainEventHandler : IDomainEventHandler<CqrsTestDomainEvent>
{
    public Task HandleAsync(CqrsTestDomainEvent domainEvent, CancellationToken cancellationToken) => Task.CompletedTask;
}
