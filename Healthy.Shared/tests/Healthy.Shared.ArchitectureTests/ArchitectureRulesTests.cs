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
        var result = LayerRules.DomainIsIndependent(Layering);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("DomainDependsOnApplication"));
        result.Failures.ShouldContain(f => f.Contains("DomainDependsOnMediatR"));
        result.Failures.ShouldContain(f => f.Contains("DomainDependsOnEntityFramework"));
    }

    [Fact]
    public void Given_CleanDomain_When_CheckingRule5A1_Then_RuleSucceeds()
    {
        LayerRules.DomainIsIndependent(Clean).IsSuccessful.ShouldBeTrue();
    }

    [Fact]
    public void Given_NoTypeInDomainNamespace_When_CheckingRule5A1_Then_RuleFailsAsVacuous()
    {
        var result = LayerRules.DomainIsIndependent(Nothing);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("would verify nothing"));
    }

    // 5.A.2

    [Fact]
    public void Given_ApplicationTypesWithForbiddenDependencies_When_CheckingRule5A2_Then_EachOffenderIsReported()
    {
        var result = LayerRules.ApplicationDoesNotDependOnInfrastructure(Layering);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("ApplicationDependsOnInfrastructure"));
        result.Failures.ShouldContain(f => f.Contains("ApplicationDependsOnEntityFramework"));
    }

    [Fact]
    public void Given_NoTypeInApplicationNamespace_When_CheckingRule5A2_Then_RuleFailsAsVacuous()
    {
        LayerRules.ApplicationDoesNotDependOnInfrastructure(Nothing).IsSuccessful.ShouldBeFalse();
    }

    // 5.A.3

    [Fact]
    public void Given_TypeDependingOnAnotherService_When_CheckingRule5A3_Then_OffenderIsReported()
    {
        var result = LayerRules.NoDependencyOnOtherServices(Layering, [$"{Root}.OtherService"]);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("DomainDependsOnOtherService"));
    }

    [Fact]
    public void Given_CleanService_When_CheckingRule5A3_Then_RuleSucceeds()
    {
        LayerRules.NoDependencyOnOtherServices(Clean, [$"{Root}.OtherService"]).IsSuccessful.ShouldBeTrue();
    }

    [Fact]
    public void Given_RealServicePrefix_When_ListingOtherServices_Then_ItExcludesItselfAndKeepsSix()
    {
        var service = new ServiceAssemblies("Healthy.Patient", TestAssembly, TestAssembly, TestAssembly, TestAssembly);

        service.OtherServicePrefixes.Count.ShouldBe(6);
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
    public void Given_CommandsAndQueriesWithValidators_When_CheckingRule5A5_Then_RuleSucceeds()
    {
        ConventionRules.EveryCommandAndQueryHasValidator(Clean, CqrsConventions.Default).IsSuccessful.ShouldBeTrue();
    }

    [Fact]
    public void Given_EmptyCqrsConventions_When_CheckingRule5A5_Then_RuleFailsAsVacuous()
    {
        var empty = new CqrsConventions([], [], [], []);

        var result = ConventionRules.EveryCommandAndQueryHasValidator(Clean, empty);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("would verify nothing"));
    }

    [Fact]
    public void Given_NamespaceWithoutAnyType_When_CheckingRule5A5_Then_RuleFailsAsVacuous()
    {
        ConventionRules.EveryCommandAndQueryHasValidator(Nothing, CqrsConventions.Default).IsSuccessful.ShouldBeFalse();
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
    public void Given_SealedAndWellNamedTypesWithAsyncHandler_When_CheckingRule5A6_Then_RuleSucceeds()
    {
        ConventionRules.HandlersAndValidatorsFollowConventions(Clean, CqrsConventions.Default).IsSuccessful.ShouldBeTrue();
    }

    [Fact]
    public void Given_EmptyCqrsConventions_When_CheckingRule5A6_Then_RuleFailsAsVacuous()
    {
        var empty = new CqrsConventions([], [], [], []);

        var result = ConventionRules.HandlersAndValidatorsFollowConventions(Clean, empty);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("would verify nothing"));
    }

    [Fact]
    public void Given_NamespaceWithoutAnyType_When_CheckingRule5A6_Then_RuleFailsAsVacuous()
    {
        ConventionRules.HandlersAndValidatorsFollowConventions(Nothing, CqrsConventions.Default).IsSuccessful.ShouldBeFalse();
    }

    // 5.A.7

    [Fact]
    public void Given_AssemblyUsingMediatR_When_CheckingRule5A7_Then_RuleFails()
    {
        var result = MessagingRules.NoMediatRDependency(TestAssembly);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.Contains("DomainDependsOnMediatR"));
    }

    // Résultat

    [Fact]
    public void Given_FailedResult_When_ThrowingIfFailed_Then_ExceptionListsViolations()
    {
        var result = LayerRules.DomainIsIndependent(Layering);

        var exception = Should.Throw<Exception>(result.ThrowIfFailed);

        exception.Message.ShouldContain("5.A.1");
        exception.Message.ShouldContain("DomainDependsOnApplication");
    }
}
