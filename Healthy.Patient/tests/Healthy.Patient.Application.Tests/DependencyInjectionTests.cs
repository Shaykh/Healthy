using System.Reflection;
using FluentValidation;
using Healthy.Patient.Application.Abstractions;
using Healthy.Patient.Application.Commands.CreatePatient;
using Healthy.Patient.Application.Commands.DeletePatient;
using Healthy.Patient.Application.Commands.UpdateLastActivityDate;
using Healthy.Patient.Application.Commands.UpdatePatient;
using Healthy.Patient.Application.DomainEvents.Handlers;
using Healthy.Patient.Application.Queries.GetPatientById;
using Healthy.Patient.Application.Queries.GetPatients;
using Healthy.Patient.Domain.Events;
using Healthy.Patient.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Cqrs.Decorators;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Application.Logging;
using Healthy.Shared.Application.Resilience;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace Healthy.Patient.Application.Tests;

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
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenRegistersFluentValidationValidators()
    {
        var services = new ServiceCollection();
        services.AddApplicationServices();

        var serviceProvider = services.BuildServiceProvider();
        var validator = serviceProvider.GetService<IValidator<CreatePatientCommand>>();
        validator.ShouldNotBeNull();
        validator.ShouldBeOfType<CreatePatientCommandValidator>();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenRegistersAllValidators()
    {
        var services = new ServiceCollection();
        services.AddApplicationServices();

        var serviceProvider = services.BuildServiceProvider();
        serviceProvider.GetService<IValidator<CreatePatientCommand>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<GetPatientByIdQuery>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<GetPatientsQuery>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<UpdatePatientCommand>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<DeletePatientCommand>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<UpdateLastActivityDateCommand>>().ShouldNotBeNull();
    }

    // Remplace les anciens contrôles sur l'enregistrement du médiateur, des behaviors et des handlers ;
    // la chaîne de décorateurs est vérifiée par les théories plus bas.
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
        DomainEventHandlerTypes().ShouldNotBeEmpty();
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

    [Theory]
    [MemberData(nameof(DomainEventHandlerNames))]
    public void GivenDomainEventHandler_WhenResolvingItsInterface_ThenTheHandlerIsResolved(string handlerName)
    {
        var handlerType = DomainEventHandlerTypes().Single(t => t.Name == handlerName);
        var handlerInterface = handlerType.GetInterfaces()
            .Single(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IDomainEventHandler<>));

        using var provider = BuildProvider();
        using var scope = provider.CreateScope();
        var handlers = scope.ServiceProvider.GetServices(handlerInterface).ToList();

        handlers.Count.ShouldBe(1);
        handlers[0]!.GetType().ShouldBe(handlerType);
    }

    [Fact]
    public void GivenApplicationAssembly_WhenListingDomainEventHandlers_ThenPatientCreatedAndUpdatedAreHandled()
    {
        DomainEventHandlerTypes().ShouldBe(
            [typeof(PatientCreatedEventHandler), typeof(PatientUpdatedEventHandler)],
            ignoreOrder: true);

        using var provider = BuildProvider();
        using var scope = provider.CreateScope();
        scope.ServiceProvider.GetServices<IDomainEventHandler<PatientCreatedEvent>>().Single().ShouldBeOfType<PatientCreatedEventHandler>();
        scope.ServiceProvider.GetServices<IDomainEventHandler<PatientUpdatedEvent>>().Single().ShouldBeOfType<PatientUpdatedEventHandler>();
    }

    public static IEnumerable<object[]> CommandNames() => CommandTypes().Select(t => new object[] { t.Name });

    public static IEnumerable<object[]> QueryNames() => QueryTypes().Select(t => new object[] { t.Name });

    public static IEnumerable<object[]> DomainEventHandlerNames() => DomainEventHandlerTypes().Select(t => new object[] { t.Name });

    private static readonly Assembly ApplicationAssembly = typeof(Healthy.Patient.Application.DependencyInjection).Assembly;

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
    /// Conteneur de l'Application Patient : les dépendances des handlers et des décorateurs (repository, unité de travail,
    /// répartiteur, outbox, corrélation, pipeline de retry) sont simulées, le reste est enregistré par <c>AddApplicationServices</c>.
    /// </summary>
    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddSingleton(Mock.Of<IPatientRepository>());
        services.AddSingleton(Mock.Of<IPatientAccountRepository>());
        services.AddSingleton(Mock.Of<IFavoriteRepository>());
        services.AddSingleton(Mock.Of<ISupportPatientAccountReader>());
        services.AddSingleton(Mock.Of<IDueAccountDeletions>());
        services.AddSingleton(Mock.Of<IPatientSystemAccess>());
        services.AddSingleton(Mock.Of<IPatientIdentityAdmin>());
        services.AddSingleton(Mock.Of<IAccessGuard>());
        services.AddSingleton(Mock.Of<ICurrentUser>());
        services.AddSingleton(Mock.Of<IEstablishmentContextAccessor>());
        services.AddSingleton(Mock.Of<IUnitOfWork>());
        services.AddSingleton(Mock.Of<IDomainEventDispatcher>());
        services.AddSingleton(Mock.Of<IOutboxWriter>());
        services.AddSingleton(Mock.Of<ICorrelationIdProvider>());
        services.AddSingleton(Mock.Of<IApplicationRetryPipeline>());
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
