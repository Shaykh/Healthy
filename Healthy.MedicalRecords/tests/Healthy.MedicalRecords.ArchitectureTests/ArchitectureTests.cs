using Healthy.Shared.Testing.Architecture;

namespace Healthy.MedicalRecords.ArchitectureTests;

/// <summary>
/// Règles d'architecture du service MedicalRecords (chantier 5.A), appliquées aux assemblies Domain, Application, Infrastructure
/// et Api. Les règles sont définies dans <c>Healthy.Shared.Testing.Architecture</c>.
/// </summary>
public sealed class ArchitectureTests
{
    private static readonly ServiceAssemblies Service = new(
        "Healthy.MedicalRecords",
        Domain: typeof(global::Healthy.MedicalRecords.Domain.Aggregates.MedicalRecord).Assembly,
        Application: typeof(global::Healthy.MedicalRecords.Application.DependencyInjection).Assembly,
        Infrastructure: typeof(global::Healthy.MedicalRecords.Infrastructure.DependencyInjection).Assembly,
        Api: typeof(global::Program).Assembly,
        HasDomainEvents: true);

    [Fact]
    public void Given_DomainLayer_When_CheckingDependencies_Then_ItDependsOnNoOtherLayerNorEfCoreNorMediatR()
    {
        LayerRules.DomainIsIndependent(Service).ThrowIfFailed();
    }

    [Fact]
    public void Given_ApplicationLayer_When_CheckingDependencies_Then_ItDoesNotDependOnInfrastructureApiOrEfCore()
    {
        LayerRules.ApplicationDoesNotDependOnInfrastructure(Service).ThrowIfFailed();
    }

    [Fact]
    public void Given_ServiceLayers_When_CheckingDependencies_Then_NoneDependsOnAnotherService()
    {
        LayerRules.NoDependencyOnOtherServices(Service).ThrowIfFailed();
    }

    [Fact]
    public void Given_DomainEventHandlers_When_CheckingDependencies_Then_NoneUsesMessagePublisher()
    {
        MessagingRules.DomainEventHandlersUseOutbox(Service).ThrowIfFailed();
    }

    [Fact]
    public void Given_CommandsAndQueries_When_CheckingValidators_Then_EachHasAValidator()
    {
        ConventionRules.EveryCommandAndQueryHasValidator(Service, CqrsConventions.Default).ThrowIfFailed();
    }

    [Fact]
    public void Given_HandlersAndValidators_When_CheckingConventions_Then_TheyAreSealedAndWellNamed()
    {
        ConventionRules.HandlersAndValidatorsFollowConventions(Service, CqrsConventions.Default).ThrowIfFailed();
    }

    // Règle 5.A.7 : activée en fin d'itération 05 (suppression de MediatR) en retirant le Skip.
    [Fact(Skip = "Rule 5.A.7 is enabled at the end of iteration 05 (MediatR removal); fails today because the Application and Api layers still reference MediatR.")]
    public void Given_ServiceAssemblies_When_CheckingMediatR_Then_NoneDependsOnIt()
    {
        MessagingRules.NoMediatRDependency(Service.Domain, Service.Application, Service.Infrastructure, Service.Api).ThrowIfFailed();
    }
}
