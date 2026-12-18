using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests.Seed;

/// <summary>Garde-fou de la catégorie <c>Seed</c> : sans interrupteur, les tests de jeu de données sont ignorés (ni la CI ni un <c>dotnet test</c> ordinaire ne créent de données).</summary>
public sealed class SeedFactAttributeTests
{
    [Fact]
    public void Given_NoSeedSwitch_When_ReadingTheSeedFact_Then_TheTestIsSkippedByDefault()
    {
        var attribute = new SeedFactAttribute();

        var enabled = string.Equals(Environment.GetEnvironmentVariable(SeedFactAttribute.SwitchName), "true", StringComparison.OrdinalIgnoreCase);
        (attribute.Skip is null).ShouldBe(enabled);
    }
}
