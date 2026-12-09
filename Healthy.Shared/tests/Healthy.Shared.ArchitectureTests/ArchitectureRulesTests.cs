using Healthy.Shared.Testing.Architecture;
using Shouldly;

namespace Healthy.Shared.ArchitectureTests;

/// <summary>
/// Prouve que chaque règle d'architecture échoue sur un type fautif (dossier <c>Faulty/</c>) et réussit sur un cas
/// propre, y compris l'échec de non-vacuité (décision D5).
/// </summary>
public sealed class ArchitectureRulesTests
{
    private const string Root = "Healthy.Shared.ArchitectureTests.Faulty";
    private static readonly System.Reflection.Assembly TestAssembly = typeof(ArchitectureRulesTests).Assembly;

    private static ServiceAssemblies Service(string caseName, bool hasDomainEvents = true) =>
        new($"{Root}.{caseName}", TestAssembly, TestAssembly, TestAssembly, TestAssembly, hasDomainEvents);

    private static readonly ServiceAssemblies Clean = Service("Clean");
    private static readonly ServiceAssemblies Layering = Service("Layering");
    private static readonly ServiceAssemblies Conventions = Service("Conventions");
    private static readonly ServiceAssemblies Nothing = Service("Nothing");

    // 5.A.1

    [Fact]
    public void Given_DomainTypesWithForbiddenDependencies_When_CheckingRule5A1_Then_EachOffenderIsReported()
    {
        var result = LayerRules.DomainIsIndependent(Layering, restrictToLayerNamespace: true);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("DomainDependsOnApplication"));
        result.Failures.ShouldContain(f => f.Contains("DomainDependsOnMediatR"));
        result.Failures.ShouldContain(f => f.Contains("DomainDependsOnEntityFramework"));
        result.Failures.ShouldContain(f => f.Contains("DomainDependsOnInfrastructure"));
        result.Failures.ShouldContain(f => f.Contains("DomainDependsOnApi"));
        result.Failures.ShouldContain(f => f.Contains("DomainDependsOnSharedApplication"));
        result.Failures.ShouldContain(f => f.Contains("DomainDependsOnSharedInfrastructure"));
        result.Failures.ShouldContain(f => f.Contains("DomainDependsOnSharedWeb"));
    }

    [Fact]
    public void Given_TypeOutsideLayerNamespaces_When_CheckingRule5A1OnWholeAssemblies_Then_OffenderIsReported()
    {
        // Mode par défaut (sans argument), celui des vrais services : un type hors des espaces de noms de couche
        // dépendant de EF Core est contrôlé.
        var result = LayerRules.DomainIsIndependent(Layering);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("OutsideTypeDependingOnEntityFramework"));
    }

    [Fact]
    public void Given_ServiceDomain_When_ListingForbiddenNamespaces_Then_AllEightAreListed()
    {
        LayerRules.DomainForbiddenNamespaces(Layering).Count.ShouldBe(8);
    }

    [Fact]
    public void Given_CleanDomain_When_CheckingRule5A1_Then_RuleSucceeds()
    {
        LayerRules.DomainIsIndependent(Clean, restrictToLayerNamespace: true).IsSuccessful.ShouldBeTrue();
    }

    [Fact]
    public void Given_NoTypeInDomainNamespace_When_CheckingRule5A1_Then_RuleFailsAsVacuous()
    {
        var result = LayerRules.DomainIsIndependent(Nothing, restrictToLayerNamespace: true);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("would verify nothing"));
    }

    // 5.A.2

    [Fact]
    public void Given_ApplicationTypesWithForbiddenDependencies_When_CheckingRule5A2_Then_EachOffenderIsReported()
    {
        var result = LayerRules.ApplicationDoesNotDependOnInfrastructure(Layering, restrictToLayerNamespace: true);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("ApplicationDependsOnInfrastructure"));
        result.Failures.ShouldContain(f => f.Contains("ApplicationDependsOnEntityFramework"));
        result.Failures.ShouldContain(f => f.Contains("ApplicationDependsOnApi"));
        result.Failures.ShouldContain(f => f.Contains("ApplicationDependsOnSharedInfrastructure"));
        result.Failures.ShouldContain(f => f.Contains("ApplicationDependsOnSharedWeb"));
    }

    [Fact]
    public void Given_TypeOutsideLayerNamespaces_When_CheckingRule5A2OnWholeAssemblies_Then_OffenderIsReported()
    {
        // Mode par défaut (sans argument), celui des vrais services.
        var result = LayerRules.ApplicationDoesNotDependOnInfrastructure(Layering);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("OutsideTypeDependingOnEntityFramework"));
    }

    [Fact]
    public void Given_ServiceApplication_When_ListingForbiddenNamespaces_Then_AllFiveAreListed()
    {
        LayerRules.ApplicationForbiddenNamespaces(Layering).Count.ShouldBe(5);
    }

    [Fact]
    public void Given_NoTypeInApplicationNamespace_When_CheckingRule5A2_Then_RuleFailsAsVacuous()
    {
        LayerRules.ApplicationDoesNotDependOnInfrastructure(Nothing, restrictToLayerNamespace: true).IsSuccessful.ShouldBeFalse();
    }

    // 5.A.3

    [Fact]
    public void Given_TypeDependingOnAnotherService_When_CheckingRule5A3_Then_OffenderIsReported()
    {
        var result = LayerRules.NoDependencyOnOtherServices(Layering, [$"{Root}.OtherService"], restrictToLayerNamespace: true);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("DomainDependsOnOtherService"));
    }

    [Fact]
    public void Given_TypeOutsideLayerNamespaces_When_CheckingRule5A3OnWholeAssemblies_Then_OffenderIsReported()
    {
        // Mode par défaut (assembly entière), celui des vrais services : un type hors des espaces de noms de couche
        // (comme Program, en espace de noms global) est contrôlé.
        var result = LayerRules.NoDependencyOnOtherServices(Layering, [$"{Root}.OtherService"]);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("OutsideTypeDependingOnOtherService"));
    }

    [Fact]
    public void Given_TypeOutsideLayerNamespaces_When_CheckingRule5A3OnLayerNamespaces_Then_OffenderIsNotSeen()
    {
        var result = LayerRules.NoDependencyOnOtherServices(Layering, [$"{Root}.OtherService"], restrictToLayerNamespace: true);

        result.Failures.ShouldNotContain(f => f.Contains("OutsideTypeDependingOnOtherService"));
    }

    [Fact]
    public void Given_CleanService_When_CheckingRule5A3_Then_RuleSucceeds()
    {
        LayerRules.NoDependencyOnOtherServices(Clean, [$"{Root}.OtherService"], restrictToLayerNamespace: true).IsSuccessful.ShouldBeTrue();
    }

    [Fact]
    public void Given_RealServicePrefix_When_ListingOtherServices_Then_ItExcludesItselfAndKeepsEight()
    {
        var service = new ServiceAssemblies("Healthy.Patient", TestAssembly, TestAssembly, TestAssembly, TestAssembly);

        service.OtherServicePrefixes.Count.ShouldBe(8);
        service.OtherServicePrefixes.ShouldContain("Healthy.Directory");
        service.OtherServicePrefixes.ShouldContain("Healthy.Compliance");
        service.OtherServicePrefixes.ShouldNotContain("Healthy.Patient");
    }

    // 5.A.4

    [Fact]
    public void Given_DomainEventHandlerUsingMessagePublisher_When_CheckingRule5A4_Then_OffenderIsReported()
    {
        var result = MessagingRules.DomainEventHandlersUseOutbox(Service("Messaging"));

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("HandlerUsingMessagePublisher"));
    }

    [Fact]
    public void Given_DomainEventHandlerOutsideHandlersNamespace_When_CheckingRule5A4_Then_OffenderIsReported()
    {
        var result = MessagingRules.DomainEventHandlersUseOutbox(Service("Messaging"));

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("MisplacedDomainEventHandler") && f.Contains("outside"));
    }

    [Fact]
    public void Given_CqrsDomainEventHandlerOutsideHandlersNamespace_When_CheckingRule5A4_Then_OffenderIsReported()
    {
        var result = MessagingRules.DomainEventHandlersUseOutbox(Service("Messaging"));

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("MisplacedCqrsDomainEventHandler") && f.Contains("outside"));
    }

    [Fact]
    public void Given_DomainEventHandlerUsingOutbox_When_CheckingRule5A4_Then_RuleSucceeds()
    {
        MessagingRules.DomainEventHandlersUseOutbox(Clean).IsSuccessful.ShouldBeTrue();
    }

    [Fact]
    public void Given_ServiceWithDomainEventsButNoHandlerType_When_CheckingRule5A4_Then_RuleFailsAsVacuous()
    {
        var result = MessagingRules.DomainEventHandlersUseOutbox(Service("NoHandlers"));

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("would verify nothing"));
    }

    [Fact]
    public void Given_ServiceWithoutDomainEventsAndNoHandlerType_When_CheckingRule5A4_Then_RuleSucceeds()
    {
        MessagingRules.DomainEventHandlersUseOutbox(Service("NoHandlers", hasDomainEvents: false)).IsSuccessful.ShouldBeTrue();
    }

    // 5.A.5

    [Fact]
    public void Given_CommandAndQueryWithoutValidator_When_CheckingRule5A5_Then_BothAreReported()
    {
        var result = ConventionRules.EveryCommandAndQueryHasValidator(Conventions, CqrsConventions.Default);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("CommandWithoutValidator"));
        result.Failures.ShouldContain(f => f.Contains("QueryWithoutValidator"));
        result.Failures.ShouldNotContain(f => f.Contains("ValidatedCommand"));
    }

    [Fact]
    public void Given_NestedCommandWithoutValidator_When_CheckingRule5A5_Then_ItIsReported()
    {
        var result = ConventionRules.EveryCommandAndQueryHasValidator(Conventions, CqrsConventions.Default);

        result.Failures.ShouldContain(f => f.Contains("NestedCommandWithoutValidator"));
    }

    [Fact]
    public void Given_NestedCommandWithNestedValidator_When_CheckingRule5A5_Then_ItIsAccepted()
    {
        var result = ConventionRules.EveryCommandAndQueryHasValidator(Clean, CqrsConventions.Default);

        result.Failures.ShouldNotContain(f => f.Contains("NestedValidatedCommand"));
    }

    [Fact]
    public void Given_ResultCommandWithoutValidator_When_CheckingRule5A5_Then_ItIsReported()
    {
        var result = ConventionRules.EveryCommandAndQueryHasValidator(Conventions, CqrsConventions.Default);

        result.Failures.ShouldContain(f => f.Contains("ResultCommandWithoutValidator"));
    }

    [Fact]
    public void Given_ConventionsMissingResultCommandInterface_When_CheckingRule5A5_Then_ResultCommandIsReportedAsUnrecognised()
    {
        var withoutResultCommand = CqrsConventions.Default with { CommandInterfaces = [typeof(Healthy.Shared.Application.Cqrs.ICommand)] };

        var result = ConventionRules.EveryCommandAndQueryHasValidator(Clean, withoutResultCommand);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("CleanResultCommand") && f.Contains("looks like a command"));
    }

    [Fact]
    public void Given_TypeNamedCommandOrQueryWithoutCqrsInterface_When_CheckingRule5A5_Then_BothAreReported()
    {
        var result = ConventionRules.EveryCommandAndQueryHasValidator(Conventions, CqrsConventions.Default);

        result.Failures.ShouldContain(f => f.Contains("OrphanCommand") && f.Contains("looks like a command"));
        result.Failures.ShouldContain(f => f.Contains("OrphanQuery") && f.Contains("looks like a query"));
    }

    [Fact]
    public void Given_CommandsAndQueriesWithValidators_When_CheckingRule5A5_Then_RuleSucceeds()
    {
        ConventionRules.EveryCommandAndQueryHasValidator(Clean, CqrsConventions.Default).IsSuccessful.ShouldBeTrue();
    }

    [Fact]
    public void Given_EmptyCqrsConventions_When_CheckingRule5A5_Then_RuleFailsAsVacuous()
    {
        var empty = new CqrsConventions([], [], [], [], []);

        var result = ConventionRules.EveryCommandAndQueryHasValidator(Clean, empty);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("would verify nothing"));
    }

    [Fact]
    public void Given_NamespaceWithoutAnyType_When_CheckingRule5A5_Then_RuleFailsAsVacuous()
    {
        ConventionRules.EveryCommandAndQueryHasValidator(Nothing, CqrsConventions.Default).IsSuccessful.ShouldBeFalse();
    }

    [Fact]
    public void Given_CqrsCommandAndQueryWithoutValidator_When_CheckingRule5A5_Then_BothAreReported()
    {
        var result = ConventionRules.EveryCommandAndQueryHasValidator(Service("CqrsInterfaces"), CqrsConventions.Default);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("CqrsCommandWithoutValidator"));
        result.Failures.ShouldContain(f => f.Contains("CqrsQueryWithoutValidator"));
    }

    // 5.A.6

    [Fact]
    public void Given_UnsealedOrMisnamedHandlerAndMisnamedValidator_When_CheckingRule5A6_Then_EachOffenderIsReported()
    {
        var result = ConventionRules.HandlersAndValidatorsFollowConventions(Conventions, CqrsConventions.Default);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("UnsealedQueryHandler") && f.Contains("sealed"));
        result.Failures.ShouldContain(f => f.Contains("ValidatedCommandRunner") && f.Contains("*CommandHandler"));
        result.Failures.ShouldContain(f => f.Contains("ValidatedCommandChecker") && f.Contains("*Validator"));
    }

    [Fact]
    public void Given_UnsealedMisnamedHandlerWithTwoTypeArguments_When_CheckingRule5A6_Then_ItIsReported()
    {
        var result = ConventionRules.HandlersAndValidatorsFollowConventions(Conventions, CqrsConventions.Default);

        result.Failures.ShouldContain(f => f.Contains("ResultCommandRunner") && f.Contains("*CommandHandler"));
        result.Failures.ShouldContain(f => f.Contains("ResultCommandRunner") && f.Contains("sealed"));
    }

    [Fact]
    public void Given_ConventionsMissingTwoArgumentHandlerInterface_When_CheckingRule5A6_Then_HandlerIsReportedAsUnrecognised()
    {
        var withoutArityTwo = CqrsConventions.Default with
        {
            CommandHandlerInterfaces = [typeof(Healthy.Shared.Application.Cqrs.ICommandHandler<>)],
        };

        var result = ConventionRules.HandlersAndValidatorsFollowConventions(Clean, withoutArityTwo);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("CleanResultCommandHandler") && f.Contains("looks like a command handler"));
    }

    [Fact]
    public void Given_TypeNamedHandlerWithoutCqrsInterface_When_CheckingRule5A6_Then_BothAreReported()
    {
        var result = ConventionRules.HandlersAndValidatorsFollowConventions(Conventions, CqrsConventions.Default);

        result.Failures.ShouldContain(f => f.Contains("OrphanCommandHandler") && f.Contains("looks like a command handler"));
        result.Failures.ShouldContain(f => f.Contains("OrphanQueryHandler") && f.Contains("looks like a query handler"));
    }

    [Fact]
    public void Given_SealedAndWellNamedTypesWithAsyncHandler_When_CheckingRule5A6_Then_RuleSucceeds()
    {
        ConventionRules.HandlersAndValidatorsFollowConventions(Clean, CqrsConventions.Default).IsSuccessful.ShouldBeTrue();
    }

    [Fact]
    public void Given_EmptyCqrsConventions_When_CheckingRule5A6_Then_RuleFailsAsVacuous()
    {
        var empty = new CqrsConventions([], [], [], [], []);

        var result = ConventionRules.HandlersAndValidatorsFollowConventions(Clean, empty);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("would verify nothing"));
    }

    [Fact]
    public void Given_NamespaceWithoutAnyType_When_CheckingRule5A6_Then_RuleFailsAsVacuous()
    {
        ConventionRules.HandlersAndValidatorsFollowConventions(Nothing, CqrsConventions.Default).IsSuccessful.ShouldBeFalse();
    }

    [Fact]
    public void Given_UnsealedOrMisnamedCqrsHandlers_When_CheckingRule5A6_Then_EachOffenderIsReported()
    {
        var result = ConventionRules.HandlersAndValidatorsFollowConventions(Service("CqrsInterfaces"), CqrsConventions.Default);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("CqrsCommandRunner") && f.Contains("*CommandHandler"));
        result.Failures.ShouldContain(f => f.Contains("CqrsCommandRunner") && f.Contains("sealed"));
        result.Failures.ShouldContain(f => f.Contains("UnsealedCqrsQueryHandler") && f.Contains("sealed"));
    }

    // 5.A.7

    [Fact]
    public void Given_AssemblyUsingMediatR_When_CheckingRule5A7_Then_RuleFails()
    {
        var result = MessagingRules.NoMediatRDependency(TestAssembly);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("DomainDependsOnMediatR"));
    }

    // Règles Shared (REV-04-006) : l'espace de noms est fixe, la liste interdite est prouvée sur des types fautifs.

    [Fact]
    public void Given_TypesDependingOnForbiddenNamespacesOfSharedDomain_When_Checking_Then_EachOffenderIsReported()
    {
        var result = LayerRules.Check("Shared.Domain", TestAssembly, $"{Root}.SharedDomain", LayerRules.SharedDomainForbiddenNamespaces, restrictToLayerNamespace: true);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("SharedDomainDependsOnApplication"));
        result.Failures.ShouldContain(f => f.Contains("SharedDomainDependsOnInfrastructure"));
        result.Failures.ShouldContain(f => f.Contains("SharedDomainDependsOnWeb"));
        result.Failures.ShouldContain(f => f.Contains("SharedDomainDependsOnEntityFramework"));
        result.Failures.ShouldContain(f => f.Contains("SharedDomainDependsOnMediatR"));
        LayerRules.SharedDomainForbiddenNamespaces.Count.ShouldBe(5);
    }

    [Fact]
    public void Given_TypesDependingOnForbiddenNamespacesOfSharedApplication_When_Checking_Then_EachOffenderIsReported()
    {
        var result = LayerRules.Check("Shared.Application", TestAssembly, $"{Root}.SharedApplication", LayerRules.SharedApplicationForbiddenNamespaces, restrictToLayerNamespace: true);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("SharedApplicationDependsOnInfrastructure"));
        result.Failures.ShouldContain(f => f.Contains("SharedApplicationDependsOnWeb"));
        result.Failures.ShouldContain(f => f.Contains("SharedApplicationDependsOnEntityFramework"));
        LayerRules.SharedApplicationForbiddenNamespaces.Count.ShouldBe(3);
    }

    // Résultat

    [Fact]
    public void Given_FailedResult_When_ThrowingIfFailed_Then_ExceptionListsViolations()
    {
        var result = LayerRules.DomainIsIndependent(Layering, restrictToLayerNamespace: true);

        var exception = Should.Throw<Exception>(result.ThrowIfFailed);

        exception.Message.ShouldContain("5.A.1");
        exception.Message.ShouldContain("DomainDependsOnApplication");
    }
}
