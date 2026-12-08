using Healthy.Shared.ArchitectureTests.Faulty.AccessGuard.Application;
using Healthy.Shared.Testing.Architecture;
using Shouldly;

namespace Healthy.Shared.ArchitectureTests;

/// <summary>Prouve que <see cref="AuthorizationRules"/> détecte un usage de <c>IAccessGuard</c> hors d'un gestionnaire Application, et passe sur le code de Healthy.Shared.</summary>
public sealed class AuthorizationRulesTests
{
    private static readonly System.Reflection.Assembly TestAssembly = typeof(GetThingQueryHandler).Assembly;
    private const string FaultyApplicationNamespace = "Healthy.Shared.ArchitectureTests.Faulty.AccessGuard.Application";

    [Fact]
    public void Given_GuardUsedByNonHandlerTypes_When_CheckingRule_Then_ControllerAndHelperAreReported()
    {
        var result = AuthorizationRules.AccessGuardIsUsedOnlyByApplicationHandlers([TestAssembly], FaultyApplicationNamespace);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.Count.ShouldBe(2);
        result.Failures.ShouldContain(f => f.Contains(nameof(ThingHelper)));
        result.Failures.ShouldContain(f => f.Contains("ThingsController"));
        result.Failures.ShouldNotContain(f => f.Contains(nameof(GetThingQueryHandler)));
    }

    [Fact]
    public void Given_SharedAssemblies_When_CheckingRule_Then_OnlyTheImplementationUsesTheGuard()
    {
        // Healthy.Shared ne contient pas de gestionnaire : l'implémentation d'IAccessGuard est écartée, aucun autre type ne le consomme.
        AuthorizationRules.AccessGuardIsUsedOnlyByApplicationHandlers(
            [typeof(Healthy.Shared.Infrastructure.Authorization.AccessGuard).Assembly, typeof(Healthy.Shared.Application.Identity.IAccessGuard).Assembly],
            "Healthy.Shared.Application").ThrowIfFailed();
    }
}
