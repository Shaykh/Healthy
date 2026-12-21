using Healthy.Directory.Domain;
using Shouldly;

namespace Healthy.Directory.Domain.Tests;

/// <summary>Normalisation du texte de recherche (RG-023) : minuscules, sans accents ni ponctuation.</summary>
public sealed class TextNormalizerTests
{
    [Theory]
    [InlineData("Pédiatre", "pediatre")]
    [InlineData("  Dr. N'Guessan-Koné  ", "dr n guessan kone")]
    [InlineData("Œil", "oeil")]
    [InlineData("Abobo-Baoulé", "abobo baoule")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Given_Text_When_Normalized_Then_ItHasNoAccentCaseOrPunctuation(string? input, string expected)
    {
        TextNormalizer.Normalize(input).ShouldBe(expected);
    }
}
