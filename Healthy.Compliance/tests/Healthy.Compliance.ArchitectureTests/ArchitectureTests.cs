using Healthy.Shared.Testing.Architecture;

namespace Healthy.Compliance.ArchitectureTests;

/// <summary>
/// Règles d'architecture du service Compliance (chantier 5.A), appliquées aux assemblies Domain, Application, Infrastructure et Api.
/// Les règles sont définies dans <c>Healthy.Shared.Testing.Architecture</c>.
/// </summary>
public sealed class ArchitectureTests
{
    private static readonly ServiceAssemblies Service = new(
        "Healthy.Compliance",
        Domain: typeof(global::Healthy.Compliance.Domain.Entities.VerificationDocument).Assembly,
        Application: typeof(global::Healthy.Compliance.Application.DependencyInjection).Assembly,
        Infrastructure: typeof(global::Healthy.Compliance.Infrastructure.DependencyInjection).Assembly,
        Api: typeof(global::Program).Assembly);

    [Fact]
    public void Given_DomainLayer_When_CheckingDependencies_Then_ItDependsOnNoOtherLayerNorEfCoreNorMediatR() =>
        LayerRules.DomainIsIndependent(Service).ThrowIfFailed();

    [Fact]
    public void Given_ApplicationLayer_When_CheckingDependencies_Then_ItDoesNotDependOnInfrastructureApiOrEfCore() =>
        LayerRules.ApplicationDoesNotDependOnInfrastructure(Service).ThrowIfFailed();

    [Fact]
    public void Given_ServiceLayers_When_CheckingDependencies_Then_NoneDependsOnAnotherService() =>
        LayerRules.NoDependencyOnOtherServices(Service).ThrowIfFailed();

    [Fact]
    public void Given_DomainEventHandlers_When_CheckingDependencies_Then_NoneUsesMessagePublisher() =>
        MessagingRules.DomainEventHandlersUseOutbox(Service).ThrowIfFailed();

    [Fact]
    public void Given_CommandsAndQueries_When_CheckingValidators_Then_EachHasAValidator() =>
        ConventionRules.EveryCommandAndQueryHasValidator(Service, CqrsConventions.Default).ThrowIfFailed();

    [Fact]
    public void Given_HandlersAndValidators_When_CheckingConventions_Then_TheyAreSealedAndWellNamed() =>
        ConventionRules.HandlersAndValidatorsFollowConventions(Service, CqrsConventions.Default).ThrowIfFailed();

    [Fact]
    public void Given_ServiceAssemblies_When_CheckingMediatR_Then_NoneDependsOnIt() =>
        MessagingRules.NoMediatRDependency(Service.Domain, Service.Application, Service.Infrastructure, Service.Api).ThrowIfFailed();

    [Fact]
    public void Given_EntitiesExposingEstablishmentId_When_CheckingMarker_Then_AllImplementIEstablishmentScoped() =>
        EstablishmentRules.EntitiesWithEstablishmentIdAreScoped([Service.Domain, Service.Infrastructure]).ThrowIfFailed();

    [Fact]
    public void Given_ServiceAssemblies_When_CheckingIgnoreQueryFilters_Then_NoCallOutsideTheAllowList() =>
        EstablishmentRules.NoIgnoreQueryFiltersCall([Service.Domain, Service.Application, Service.Infrastructure, Service.Api]).ThrowIfFailed();

    [Fact]
    public void Given_ServiceAssemblies_When_CheckingIntegrationEvents_Then_EveryEventTypeIsClassified() =>
        MessagingRules.IntegrationEventsAreClassified([Service.Domain, Service.Application, Service.Infrastructure, Service.Api]).ThrowIfFailed();

    [Fact]
    public void Given_ServiceAssemblies_When_CheckingAccessGuardUsage_Then_OnlyApplicationHandlersUseIt() =>
        AuthorizationRules.AccessGuardIsUsedOnlyByApplicationHandlers([Service.Domain, Service.Application, Service.Infrastructure, Service.Api], Service.ApplicationNamespace).ThrowIfFailed();
}
