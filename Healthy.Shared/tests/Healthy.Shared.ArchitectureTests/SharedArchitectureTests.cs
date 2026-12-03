using Healthy.Shared.Testing.Architecture;

namespace Healthy.Shared.ArchitectureTests;

/// <summary>
/// Règles d'architecture appliquées aux assemblies de <c>Healthy.Shared</c>.
/// </summary>
public sealed class SharedArchitectureTests
{
    private static readonly System.Reflection.Assembly SharedDomain = typeof(Healthy.Shared.Domain.Common.Result).Assembly;
    private static readonly System.Reflection.Assembly SharedApplication = typeof(Healthy.Shared.Application.Cqrs.ICommand).Assembly;

    [Fact]
    public void Given_SharedDomain_When_CheckingDependencies_Then_ItDoesNotDependOnUpperLayersEfCoreOrMediatR()
    {
        LayerRules.SharedDomainIsIndependent(SharedDomain).ThrowIfFailed();
    }

    [Fact]
    public void Given_SharedApplication_When_CheckingDependencies_Then_ItDoesNotDependOnInfrastructureWebOrEfCore()
    {
        LayerRules.SharedApplicationIsIndependent(SharedApplication).ThrowIfFailed();
    }

    // Règle 5.A.7 : aucune dépendance à MediatR (activée à la fin de l'itération 05).
    [Fact]
    public void Given_SharedAssemblies_When_CheckingMediatR_Then_NoneDependsOnIt()
    {
        MessagingRules.NoMediatRDependency(SharedDomain, SharedApplication).ThrowIfFailed();
    }

    // Règle 9.M.1 (itération 09, D6) : les 16 événements d'intégration réels sont tous classifiés (au moins un événement est exigé).
    [Fact]
    public void Given_SharedIntegrationEvents_When_CheckingClassification_Then_EveryEventTypeIsClassified()
    {
        MessagingRules.IntegrationEventsAreClassified([typeof(Healthy.Shared.IntegrationEvents.IntegrationEvent).Assembly], requireAtLeastOneEvent: true).ThrowIfFailed();
    }
}
