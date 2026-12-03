using Healthy.Shared.ArchitectureTests.Faulty.Establishment;
using Healthy.Shared.Testing.Architecture;
using Shouldly;
using Xunit.Sdk;

namespace Healthy.Shared.ArchitectureTests;

/// <summary>
/// Prouve que les règles <see cref="EstablishmentRules"/> détectent une violation (types fautifs de <c>Faulty/FaultyEstablishmentTypes.cs</c>)
/// et qu'elles passent sur le code de Healthy.Shared.
/// </summary>
public sealed class EstablishmentRulesTests
{
    private static readonly System.Reflection.Assembly TestAssembly = typeof(UnscopedEntity).Assembly;
    private const string BypassType = "Healthy.Shared.ArchitectureTests.Faulty.Establishment.FilterBypass";

    [Fact]
    public void Given_EntityExposingEstablishmentIdWithoutMarker_When_CheckingRule_Then_ItIsReported()
    {
        var result = EstablishmentRules.EntitiesWithEstablishmentIdAreScoped([TestAssembly]);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldHaveSingleItem().ShouldContain(nameof(UnscopedEntity));
    }

    [Fact]
    public void Given_ExplicitException_When_CheckingRule_Then_TheTypeIsExempted()
    {
        var result = EstablishmentRules.EntitiesWithEstablishmentIdAreScoped([TestAssembly], [typeof(UnscopedEntity).FullName!]);

        result.IsSuccessful.ShouldBeTrue();
    }

    [Fact]
    public void Given_ViolationReported_When_ThrowingIfFailed_Then_TestExceptionNamesTheType()
    {
        var result = EstablishmentRules.EntitiesWithEstablishmentIdAreScoped([TestAssembly]);

        Should.Throw<XunitException>(result.ThrowIfFailed).Message.ShouldContain(nameof(UnscopedEntity));
    }

    [Fact]
    public void Given_SharedDomain_When_CheckingScopedRule_Then_NoViolation()
    {
        EstablishmentRules.EntitiesWithEstablishmentIdAreScoped([typeof(Healthy.Shared.Domain.Common.Result).Assembly]).ThrowIfFailed();
    }

    [Fact]
    public void Given_VoluntaryCallsToIgnoreQueryFilters_When_AnalysingMethodBodies_Then_AllThreeFormsAreDetectedWithTheirOriginMethod()
    {
        var result = EstablishmentRules.NoIgnoreQueryFiltersCall([TestAssembly]);

        result.IsSuccessful.ShouldBeFalse();
        result.Failures.ShouldContain(f => f.StartsWith($"{BypassType}.Direct "));
        result.Failures.ShouldContain(f => f.StartsWith($"{BypassType}.InAsyncMethod "));
        result.Failures.ShouldContain(f => f.StartsWith($"{BypassType}.InLambda "));
        result.Failures.Count.ShouldBe(3);
    }

    [Fact]
    public void Given_CleanType_When_AnalysingMethodBodies_Then_ItIsNotReported()
    {
        var result = EstablishmentRules.NoIgnoreQueryFiltersCall([TestAssembly]);

        result.Failures.ShouldNotContain(f => f.Contains("CleanQueries"));
    }

    [Fact]
    public void Given_AllowListByType_When_AnalysingMethodBodies_Then_NoViolation()
    {
        EstablishmentRules.NoIgnoreQueryFiltersCall([TestAssembly], [BypassType]).IsSuccessful.ShouldBeTrue();
    }

    [Fact]
    public void Given_AllowListByMethod_When_AnalysingMethodBodies_Then_OnlyListedMethodsAreAllowed()
    {
        var result = EstablishmentRules.NoIgnoreQueryFiltersCall([TestAssembly], [$"{BypassType}.Direct", $"{BypassType}.InLambda"]);

        result.Failures.ShouldHaveSingleItem().ShouldContain("InAsyncMethod");
    }

    [Fact]
    public void Given_SharedAssemblies_When_CheckingIgnoreQueryFilters_Then_NoCall()
    {
        EstablishmentRules.NoIgnoreQueryFiltersCall(
        [
            typeof(Healthy.Shared.Domain.Common.Result).Assembly,
            typeof(Healthy.Shared.Application.Cqrs.ICommand).Assembly,
            typeof(Healthy.Shared.Infrastructure.Establishments.EstablishmentContext).Assembly,
            typeof(Healthy.Shared.Web.ErrorResultExtensions).Assembly
        ]).ThrowIfFailed();
    }
}
