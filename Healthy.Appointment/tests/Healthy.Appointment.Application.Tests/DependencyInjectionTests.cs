using System.Reflection;
using FluentValidation;
using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Application.Commands.BookAppointment;
using Healthy.Appointment.Application.Commands.DeleteAvailabilityRule;
using Healthy.Appointment.Application.Commands.UnblockSlots;
using Healthy.Appointment.Application.DomainEvents.Handlers;
using Healthy.Appointment.Application.Queries.GetAppointment;
using Healthy.Appointment.Domain.Events;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Cqrs.Decorators;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Application.Logging;
using Healthy.Shared.Application.Resilience;
using Healthy.Shared.Domain.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Shouldly;

namespace Healthy.Appointment.Application.Tests;

public class DependencyInjectionTests
{
    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenReturnsServiceCollection()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        var result = services.AddApplicationServices();

        // Assert
        result.ShouldBe(services);
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenRegistersFluentValidationValidators()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplicationServices();

        // Assert
        var serviceProvider = services.BuildServiceProvider();
        var validator = serviceProvider.GetService<IValidator<BookAppointmentCommand>>();
        validator.ShouldNotBeNull();
        validator.ShouldBeOfType<BookAppointmentCommandValidator>();
    }

    [Fact]
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenRegistersAllValidators()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplicationServices();

        // Assert
        var serviceProvider = services.BuildServiceProvider();

        // Verify a few validators are registered
        serviceProvider.GetService<IValidator<BookAppointmentCommand>>().ShouldNotBeNull();
        serviceProvider.GetService<IValidator<GetAppointmentQuery>>().ShouldNotBeNull();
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
    public void GivenServiceCollection_WhenAddingApplicationServices_ThenCanResolveValidatorServices()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddApplicationServices();

        // Assert
        var serviceProvider = services.BuildServiceProvider();

        // Verify validators can be resolved
        var createValidator = serviceProvider.GetService<IValidator<BookAppointmentCommand>>();
        createValidator.ShouldNotBeNull();

        var getByIdValidator = serviceProvider.GetService<IValidator<GetAppointmentQuery>>();
        getByIdValidator.ShouldNotBeNull();
    }

    [Fact]
    public void GivenApplicationAssembly_WhenListingCommandsAndQueries_ThenAllKindsAreFound()
    {
        // Non-vacuité : les théories ci-dessous énumèrent ces types par réflexion.
        CommandTypes().ShouldNotBeEmpty();
        QueryTypes().ShouldNotBeEmpty();
        DomainEventHandlerTypes().ShouldNotBeEmpty();
        ArityOneCommandTypes().ShouldNotBeEmpty();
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

    [Fact]
    public void GivenApplicationAssembly_WhenListingArityOneCommands_ThenTheTwoAgendaCommandsAreFound()
    {
        // Les commandes sans résultat (ICommand) exposent le piège de l'arité 1 (D9).
        ArityOneCommandTypes().Select(t => t.Name).ShouldBe(
        [
            // Itération 16 : l'ancien modèle (cinq commandes sans résultat) est retiré ; restent les deux commandes de l'agenda (itération 15).
            nameof(DeleteAvailabilityRuleCommand),
            nameof(UnblockSlotsCommand),
        ], ignoreOrder: true);
    }

    [Theory]
    [MemberData(nameof(ArityOneCommandNames))]
    public void GivenArityOneCommand_WhenResolvingItsHandler_ThenItIsReachableOnlyThroughTheTwoParameterInterface(string commandName)
    {
        // La commande est à arité 1 (ICommand) : seule la forme ICommandHandler<Cmd, Result> est résolvable (D9) ;
        // un contrôleur qui injecterait ICommandHandler<Cmd> échouerait à la première requête.
        var commandType = ArityOneCommandTypes().Single(t => t.Name == commandName);

        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetService(typeof(ICommandHandler<,>).MakeGenericType(commandType, typeof(Result))).ShouldNotBeNull();
        scope.ServiceProvider.GetService(typeof(ICommandHandler<>).MakeGenericType(commandType)).ShouldBeNull();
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
    public void GivenApplicationAssembly_WhenListingDomainEventHandlers_ThenTheSixAppointmentEventsAreHandled()
    {
        DomainEventHandlerTypes().ShouldBe(
        [
            typeof(AppointmentBookedEventHandler),
            typeof(AppointmentRescheduledEventHandler),
            typeof(AppointmentCancelledEventHandler),
            // Itération 17 (paiement en ligne)
            typeof(AppointmentPaymentRequestedEventHandler),
            typeof(AppointmentExpiredEventHandler),
            typeof(AppointmentPaymentUnappliedEventHandler),
        ], ignoreOrder: true);

        using var provider = BuildProvider();
        using var scope = provider.CreateScope();
        scope.ServiceProvider.GetServices<IDomainEventHandler<AppointmentBookedEvent>>().Single().ShouldBeOfType<AppointmentBookedEventHandler>();
        scope.ServiceProvider.GetServices<IDomainEventHandler<AppointmentRescheduledEvent>>().Single().ShouldBeOfType<AppointmentRescheduledEventHandler>();
        scope.ServiceProvider.GetServices<IDomainEventHandler<AppointmentCancelledEvent>>().Single().ShouldBeOfType<AppointmentCancelledEventHandler>();
    }

    public static IEnumerable<object[]> CommandNames() => CommandTypes().Select(t => new object[] { t.Name });

    public static IEnumerable<object[]> QueryNames() => QueryTypes().Select(t => new object[] { t.Name });

    public static IEnumerable<object[]> ArityOneCommandNames() => ArityOneCommandTypes().Select(t => new object[] { t.Name });

    public static IEnumerable<object[]> DomainEventHandlerNames() => DomainEventHandlerTypes().Select(t => new object[] { t.Name });

    private static readonly Assembly ApplicationAssembly = typeof(Healthy.Appointment.Application.DependencyInjection).Assembly;

    private static List<Type> CommandTypes() => TypesImplementing(typeof(ICommand<>));

    private static List<Type> QueryTypes() => TypesImplementing(typeof(IQuery<>));

    private static List<Type> ArityOneCommandTypes() =>
        ApplicationAssembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ICommand).IsAssignableFrom(t))
            .ToList();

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
    /// Conteneur de l'Application Appointment : les dépendances des handlers et des décorateurs (repository, unité de travail,
    /// répartiteur, outbox, corrélation, pipeline de retry) sont simulées, le reste est enregistré par AddApplicationServices.
    /// </summary>
    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddSingleton(Mock.Of<IAppointmentRepository>());
        services.AddSingleton(Mock.Of<IUnitOfWork>());
        services.AddSingleton(Mock.Of<IDomainEventDispatcher>());
        services.AddSingleton(Mock.Of<IOutboxWriter>());
        services.AddSingleton(Mock.Of<ICorrelationIdProvider>());
        services.AddSingleton(Mock.Of<IApplicationRetryPipeline>());
        // Dépendances de l'agenda (itération 15) : ports du domaine et contexte d'établissement, simulés.
        services.AddSingleton(Mock.Of<IAgendaRepository>());
        services.AddSingleton(Mock.Of<IProfessionalWindowsReader>());
        services.AddSingleton(Mock.Of<IProfessionalLock>());
        // Réservation (itération 16)
        services.AddSingleton(Mock.Of<IAppointmentSystemAccess>());
        services.AddSingleton(Mock.Of<IPatientLock>());
        services.AddSingleton(Mock.Of<IWaitlistRepository>());
        services.AddSingleton(Mock.Of<IListingRepository>());
        services.AddSingleton(Mock.Of<IBookingEligibilityRepository>());
        services.AddSingleton(Mock.Of<IGuardianshipDirectory>());
        services.AddSingleton(Mock.Of<IWaitlistOfferGate>());
        // Paiement en ligne (itération 17)
        services.AddSingleton(Mock.Of<IPaymentHoldGate>());
        services.AddSingleton(Mock.Of<ISupportAppointmentsReader>());
        services.AddSingleton(Options.Create(new BookingOptions()));
        services.AddSingleton(Mock.Of<IAccessGuard>());
        services.AddSingleton(Mock.Of<IEstablishmentContext>());
        services.AddSingleton(Mock.Of<IEstablishmentContextAccessor>());
        services.AddSingleton(Mock.Of<ICurrentUser>());
        services.AddSingleton(Options.Create(new AgendaOptions()));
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
