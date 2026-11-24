using Healthy.Shared.Testing.Architecture;

namespace Healthy.Shared.ArchitectureTests;

/// <summary>
/// Règles d'architecture appliquées aux assemblies de <c>Healthy.Shared</c>.
/// </summary>
public sealed class SharedArchitectureTests
{
    private static readonly System.Reflection.Assembly SharedDomain = typeof(Healthy.Shared.Domain.Common.Result).Assembly;
    private static readonly System.Reflection.Assembly SharedApplication = typeof(Healthy.Shared.Application.Common.ICommand).Assembly;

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

    // Règle 5.A.7 : activée en fin d'itération 05 (suppression de MediatR) en retirant le Skip.
    [Fact(Skip = "Rule 5.A.7 is enabled at the end of iteration 05 (MediatR removal); fails today because Shared.Application still references MediatR.")]
    public void Given_SharedAssemblies_When_CheckingMediatR_Then_NoneDependsOnIt()
    {
        MessagingRules.NoMediatRDependency(SharedDomain, SharedApplication).ThrowIfFailed();
    }
}
